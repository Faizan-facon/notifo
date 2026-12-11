// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FirebaseAdmin.Messaging;
using Squidex.Text;

namespace Notifo.Domain.Integrations.Firebase;

public static class UserNotificationExtensions
{
    public static Message ToFirebaseMessage(this MobilePushMessage source, DateTimeOffset now)
    {
        var message = new Message
        {
#pragma warning disable CS0618 // The device token is an FCM registration token, not an installation ID.
            Token = source.DeviceToken
#pragma warning restore CS0618
        };

        if (source.Wakeup)
        {
            message.Data =
                new Dictionary<string, string>()
                    .WithNonEmpty("id", source.NotificationId.ToString());

            message.Apns = new ApnsConfig
            {
                Headers = new Dictionary<string, string>
                {
                    ["apns-push-type"] = "background",
                    ["apns-priority"] = "5"
                },
                Aps = new Aps
                {
                    ContentAvailable = true
                }
            };

            return message;
        }

        message.Data =
            new Dictionary<string, string>()
                .WithNonEmpty("id", source.NotificationId.ToString())
                .WithNonEmpty("confirmLink", source.ConfirmLink)
                .WithNonEmpty("confirmText", source.ConfirmText)
                .WithNonEmpty("confirmUrl", source.ConfirmUrl)
                .WithNonEmpty("isConfirmed", source.IsConfirmed.ToString())
                .WithNonEmpty("imageLarge", source.ImageLarge)
                .WithNonEmpty("imageSmall", source.ImageSmall)
                .WithNonEmpty("linkText", source.LinkText)
                .WithNonEmpty("linkUrl", source.LinkUrl)
                .WithNonEmpty("silent", source.Silent.ToString())
                .WithNonEmpty("trackingToken", source.TrackingToken)
                .WithNonEmpty("trackDeliveredUrl", source.TrackDeliveredUrl)
                .WithNonEmpty("trackSeenUrl", source.TrackSeenUrl)
                .WithNonEmpty("trackingUrl", source.TrackSeenUrl)
                .WithNonEmpty("data", source.Data);

        var (category, collapseKey) = ParsePushHints(source.Data);

        var androidConfig = new AndroidConfig
        {
            Data =
                new Dictionary<string, string>()
                    .WithNonEmpty("subject", source.Subject)
                    .WithNonEmpty("body", source.Body),

            // Always high, even when the event data says priority "normal": Android messages are data-only,
            // so the app has to be woken up to build and show the notification itself. A normal-priority
            // data message can be deferred indefinitely by Doze. The apns-priority header is not touched either.
            Priority = Priority.High
        };

        // No AndroidConfig.CollapseKey on purpose: FCM keeps at most 4 collapse keys per offline device and
        // drops older pending messages that share a key, so distinct alerts could be lost. The app replaces
        // repeats itself using the collapseKey inside the "data" JSON.

        var apsAlert = new ApsAlert
        {
            Title = source.Subject
        };

        if (!string.IsNullOrWhiteSpace(source.Body))
        {
            apsAlert.Body = source.Body;
        }

        var apnsHeaders = new Dictionary<string, string>
        {
            ["apns-collapse-id"] = collapseKey ?? source.NotificationId.ToString()!,
            ["apns-push-type"] = "alert"
        };

        if (source.TimeToLiveInSeconds is { } timeToLive)
        {
            androidConfig.TimeToLive = TimeSpan.FromSeconds(timeToLive);

            if (timeToLive == 0)
            {
                apnsHeaders["apns-expiration"] = "0";
            }
            else
            {
                var unixTimeSeconds = now.AddSeconds(timeToLive).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

                apnsHeaders["apns-expiration"] = unixTimeSeconds;
            }
        }

        var apnsConfig = new ApnsConfig
        {
            Headers = apnsHeaders,
            Aps = new Aps
            {
                Alert = apsAlert,
                MutableContent = true,
                ThreadId = category
            }
        };

        message.Android = androidConfig;
        message.Apns = apnsConfig;

        return message;
    }

    private const int MaxCategoryLength = 64;
    private const int MaxCollapseKeyBytes = 64;

    // The event data is a free-form string. When it is a JSON object it may carry hints for the push transport
    // (see notification-contract-v2, section 4). Anything unexpected means "no hints", never an exception.
    private static (string? Category, string? CollapseKey) ParsePushHints(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return default;
        }

        var trimmed = data.AsSpan().TrimStart();

        if (trimmed.Length == 0 || trimmed[0] != '{')
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(data);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return default;
            }

            return (
                SanitizeCategory(GetString(root, "category")),
                NormalizeCollapseKey(GetString(root, "collapseKey")));
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string? GetString(JsonElement root, string propertyName)
    {
        if (root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    private static string? SanitizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        var sb = new StringBuilder(Math.Min(category.Length, MaxCategoryLength));

        foreach (var c in category.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-')
            {
                sb.Append(c);

                if (sb.Length == MaxCategoryLength)
                {
                    break;
                }
            }
        }

        return sb.Length > 0 ? sb.ToString() : null;
    }

    private static string? NormalizeCollapseKey(string? collapseKey)
    {
        if (string.IsNullOrWhiteSpace(collapseKey))
        {
            return null;
        }

        collapseKey = collapseKey.Trim();

        // APNs rejects collapse ids longer than 64 bytes, and the value travels as an HTTP/2 header, so it must be
        // visible ASCII. Otherwise use a stable short hash, so that the same key still collapses the same way.
        if (Encoding.UTF8.GetByteCount(collapseKey) > MaxCollapseKeyBytes || collapseKey.Any(c => c < 0x21 || c > 0x7E))
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(collapseKey));

            return Convert.ToHexString(hash, 0, 16).ToLowerInvariant();
        }

        return collapseKey;
    }

    private static Dictionary<string, string> WithNonEmpty(this Dictionary<string, string> dictionary, string propertyName, string? propertyValue)
    {
        if (!string.IsNullOrWhiteSpace(propertyValue))
        {
            dictionary[propertyName.ToCamelCase()] = propertyValue;
        }

        return dictionary;
    }
}
