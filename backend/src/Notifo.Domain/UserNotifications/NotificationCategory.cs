// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Notifo.Domain.Integrations;

namespace Notifo.Domain.UserNotifications;

public static class NotificationCategory
{
    // Notifications without a category belong to this category.
    public const string General = "general";

    public const int MaxLength = 400;

    public static string? Normalize(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        var result = category.Trim().ToLowerInvariant();
        // Some databases cannot store control characters like the null character.
        if (result.Any(char.IsControl))
        {
            result = string.Concat(result.Where(x => !char.IsControl(x))).Trim();
        }

        if (result.Length > MaxLength)
        {
            // Do not cut a surrogate pair into two halves.
            var length = char.IsHighSurrogate(result[MaxLength - 1]) ? MaxLength - 1 : MaxLength;

            result = result[..length];
        }

        return result.Length > 0 ? result : null;
    }

    public static string? FromNotification(BaseUserNotification notification)
    {
        // The category of the event data has priority over the properties. Null means general.
        using (var document = EventData.ParseObject(notification.Data))
        {
            if (document != null)
            {
                var category = Normalize(EventData.GetString(document.RootElement, "category"));
                if (category != null)
                {
                    return category;
                }
            }
        }

        return notification.Properties?.TryGetValue("category", out var property) == true ? Normalize(property) : null;
    }
}
