// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using System.Globalization;

namespace Notifo.Domain.Integrations.Firebase;

public class UserNotificationExtensionsTests
{
    private readonly Guid id = Guid.Parse("d9e3afe8-06a2-493e-b7a7-03a4aba61544");
    private readonly DateTimeOffset now = new DateTimeOffset(2022, 12, 11, 10, 9, 8, default);
    private readonly string token = "token1";

    [Fact]
    public Task Should_generate_firebase_message()
    {
        var source = new MobilePushMessage
        {
            Body = "My Body",
            Subject = "My Subject",
            ConfirmText = "My Confirm",
            ConfirmUrl = "https://confirm.notifo.com",
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            Data = "data1",
            ImageSmall = "https://raw.githubusercontent.com/notifo-io/notifo/main/backend/src/Notifo/wwwroot/placeholder.png",
            ImageLarge = "https://raw.githubusercontent.com/notifo-io/notifo/main/backend/src/Notifo/wwwroot/placeholder-large.png",
            IsConfirmed = true,
            Silent = false,
            LinkText = "My Link",
            LinkUrl = "https://app.notifo.io",
            NotificationId = id,
            TrackDeliveredUrl = "https://track-delivered.notifo.com",
            TrackSeenUrl = "https://track-seen.notifo.com",
        };

        var message = source.ToFirebaseMessage(now);

        return Verify(message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Should_not_include_empty_fields_in_firebase_message(string? emptyText)
    {
        var source = new MobilePushMessage
        {
            Body = emptyText,
            Subject = "My Subject",
            ConfirmText = emptyText,
            ConfirmUrl = "https://confirm.notifo.com",
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            ImageLarge = emptyText,
            ImageSmall = emptyText,
            NotificationId = id,
            TrackDeliveredUrl = emptyText,
            TrackSeenUrl = emptyText
        };

        var message = source.ToFirebaseMessage(now);

        Assert.False(message.Apns.Aps.ContentAvailable);
        Assert.DoesNotContain("body", message.Data);
        Assert.DoesNotContain("imageLarge", message.Data);
        Assert.DoesNotContain("imageSmall", message.Data);
        Assert.DoesNotContain("trackDeliveredUrl", message.Data);
        Assert.DoesNotContain("trackingUrl", message.Data);
    }

    [Fact]
    public Task Should_create_silent_notification_when_flag_is_true()
    {
        var source = new MobilePushMessage
        {
            DeviceToken = token,
            DeviceType = MobileDeviceType.iOS,
            NotificationId = id,
            Wakeup = true
        };

        var message = source.ToFirebaseMessage(now);

        return Verify(message);
    }

    [Fact]
    public Task Should_include_time_to_live_property_if_set()
    {
        var timeToLive = 1000;

        var source = new MobilePushMessage
        {
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            NotificationId = id,
            TimeToLiveInSeconds = timeToLive
        };

        var message = source.ToFirebaseMessage(now);

        var timeToLiveSec = now.AddSeconds(1000).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        Assert.Equal(timeToLiveSec, message.Apns.Headers["apns-expiration"]);
        Assert.Equal(timeToLive, message.Android.TimeToLive?.TotalSeconds);

        return Verify(message);
    }

    [Fact]
    public Task Should_set_time_to_live_to_zero_if_set_to_zero()
    {
        var timeToLive = 0;

        var source = new MobilePushMessage
        {
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            NotificationId = id,
            TimeToLiveInSeconds = 0
        };

        var message = source.ToFirebaseMessage(now);

        var timeToLiveSec = "0";

        Assert.Equal(timeToLiveSec, message.Apns.Headers["apns-expiration"]);
        Assert.Equal(timeToLive, message.Android.TimeToLive?.TotalSeconds);

        return Verify(message);
    }

    [Fact]
    public Task Should_not_include_time_to_live_property_if_not_set()
    {
        var source = new MobilePushMessage
        {
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            NotificationId = id
        };

        var message = source.ToFirebaseMessage(now);

        Assert.DoesNotContain("apns-expiration", message.Apns.Headers);
        Assert.Null(message.Android.TimeToLive);

        return Verify(message);
    }

    [Fact]
    public void Should_map_category_and_collapse_key_from_json_data()
    {
        var data = "{\"app\":\"financialsace\",\"category\":\"stock\",\"priority\":\"normal\",\"collapseKey\":\"erp.inventory.stock.low:ITM-1\",\"route\":\"/x\"}";

        var message = CreateMessage(data);

        Assert.Equal(data, message.Data["data"]);
        Assert.Equal("stock", message.Apns.Aps.ThreadId);
        Assert.Equal("erp.inventory.stock.low:ITM-1", message.Apns.Headers["apns-collapse-id"]);
        Assert.Null(message.Android.CollapseKey);
        Assert.Equal(FirebaseAdmin.Messaging.Priority.High, message.Android.Priority);
        Assert.Equal("alert", message.Apns.Headers["apns-push-type"]);
        Assert.DoesNotContain("apns-priority", message.Apns.Headers);
    }

    [Fact]
    public void Should_sanitize_category()
    {
        var category = "Stock Alerts/" + new string('x', 100);

        var message = CreateMessage($"{{\"category\":\"{category}\"}}");

        Assert.Equal(64, message.Apns.Aps.ThreadId.Length);
        Assert.StartsWith("stockalertsx", message.Apns.Aps.ThreadId, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_hash_long_collapse_key()
    {
        var longKey = "erp.inventory.stock.low:" + new string('A', 100);

        var message1 = CreateMessage($"{{\"collapseKey\":\"{longKey}\"}}");
        var message2 = CreateMessage($"{{\"collapseKey\":\"{longKey}\"}}");

        var collapseId = message1.Apns.Headers["apns-collapse-id"];

        Assert.Equal(32, collapseId.Length);
        Assert.Matches("^[0-9a-f]{32}$", collapseId);
        Assert.Null(message1.Android.CollapseKey);
        Assert.Equal(collapseId, message2.Apns.Headers["apns-collapse-id"]);
    }

    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    public void Should_hash_collapse_key_only_above_64_bytes(int length, bool hashed)
    {
        var key = new string('k', length);

        var message = CreateMessage($"{{\"collapseKey\":\"{key}\"}}");

        Assert.Equal(hashed, message.Apns.Headers["apns-collapse-id"] != key);
    }

    [Theory]
    [InlineData("erp.stock:CAF\u00c9-1")]
    [InlineData("k\\n1")]
    [InlineData("a b")]
    public void Should_hash_collapse_key_with_non_header_characters(string jsonKey)
    {
        var message = CreateMessage($"{{\"collapseKey\":\"{jsonKey}\"}}");

        Assert.Matches("^[0-9a-f]{32}$", message.Apns.Headers["apns-collapse-id"]);
    }

    [Fact]
    public void Should_hash_multibyte_collapse_key_by_bytes()
    {
        var key = new string('\u20ac', 22);

        var message = CreateMessage($"{{\"collapseKey\":\"{key}\"}}");

        Assert.Matches("^[0-9a-f]{32}$", message.Apns.Headers["apns-collapse-id"]);
    }

    [Fact]
    public void Should_keep_allowed_category_characters()
    {
        var message = CreateMessage("{\"category\":\"hr_payroll-2.x\"}");

        Assert.Equal("hr_payroll-2.x", message.Apns.Aps.ThreadId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("data1")]
    [InlineData("{not json")]
    [InlineData("[1,2,3]")]
    [InlineData("\"stock\"")]
    [InlineData("{}")]
    [InlineData("{\"app\":\"financialsace\"}")]
    [InlineData("{\"category\":42,\"collapseKey\":null}")]
    [InlineData("{\"category\":\"  \",\"collapseKey\":\" \"}")]
    [InlineData("{\"category\":\"!!!\"}")]
    public void Should_not_set_hints_for_invalid_or_missing_data(string? data)
    {
        var message = CreateMessage(data);

        Assert.Null(message.Apns.Aps.ThreadId);
        Assert.Null(message.Android.CollapseKey);
        Assert.Equal(id.ToString(), message.Apns.Headers["apns-collapse-id"]);
        Assert.Equal(FirebaseAdmin.Messaging.Priority.High, message.Android.Priority);
    }

    [Fact]
    public void Should_not_set_hints_for_wakeup_message()
    {
        var source = new MobilePushMessage
        {
            DeviceToken = token,
            DeviceType = MobileDeviceType.iOS,
            NotificationId = id,
            Data = "{\"category\":\"stock\",\"collapseKey\":\"k1\"}",
            Wakeup = true
        };

        var message = source.ToFirebaseMessage(now);

        Assert.Null(message.Apns.Aps.ThreadId);
        Assert.Null(message.Android);
        Assert.DoesNotContain("apns-collapse-id", message.Apns.Headers);
    }

    private FirebaseAdmin.Messaging.Message CreateMessage(string? data)
    {
        var source = new MobilePushMessage
        {
            Subject = "My Subject",
            DeviceToken = token,
            DeviceType = MobileDeviceType.Android,
            NotificationId = id,
            Data = data
        };

        return source.ToFirebaseMessage(now);
    }
}
