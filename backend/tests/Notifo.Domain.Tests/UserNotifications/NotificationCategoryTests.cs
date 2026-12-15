// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

namespace Notifo.Domain.UserNotifications;

public class NotificationCategoryTests
{
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("", null, null)]
    [InlineData("{\"category\":\" Stock \"}", null, "stock")]
    [InlineData("{\"category\":\"stock\"}", "credit", "stock")]
    [InlineData("{\"category\":5}", "Credit", "credit")]
    [InlineData("{\"category\":\"  \"}", "credit", "credit")]
    [InlineData("{\"category\":\"\\ud800\"}", "credit", "credit")]
    [InlineData("{\"category\":\"a\\u0000b\"}", null, "ab")]
    [InlineData("[\"stock\"]", null, null)]
    [InlineData("{broken", "credit", "credit")]
    public void Should_get_category(string? data, string? property, string? expected)
    {
        var notification = new UserNotification { Data = data };

        if (property != null)
        {
            notification.Properties = new NotificationProperties { ["category"] = property };
        }

        Assert.Equal(expected, NotificationCategory.FromNotification(notification));
    }

    [Fact]
    public void Should_limit_length_without_splitting_surrogate_pairs()
    {
        var value = new string('a', NotificationCategory.MaxLength - 1) + "\U0001F600";

        Assert.Equal(new string('a', NotificationCategory.MaxLength - 1), NotificationCategory.Normalize(value));
    }

    [Fact]
    public void Should_merge_counts_sorted_by_name()
    {
        var result = UserNotificationCategoryCount.Merge(
        [
            ("stock", 2, 1),
            (null, 1, 1),
            ("general", 1, 0),
            ("credit", 1, 0),
            ("stock", 3, 0)
        ]);

        Assert.Equal(
        [
            new UserNotificationCategoryCount("credit", 1, 0),
            new UserNotificationCategoryCount("general", 2, 1),
            new UserNotificationCategoryCount("stock", 5, 1)
        ], result);
    }
}
