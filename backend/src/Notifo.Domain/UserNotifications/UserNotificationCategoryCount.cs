// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

#pragma warning disable SA1313 // Parameter names should begin with lower-case letter

namespace Notifo.Domain.UserNotifications;

public sealed record UserNotificationCategoryCount(string Category, int Total, int Unseen)
{
    public static IReadOnlyList<UserNotificationCategoryCount> Merge(IEnumerable<(string? Category, int Total, int Unseen)> groups)
    {
        // Combine the database groups, sorted by name. A missing category counts as general.
        return groups
            .GroupBy(x => x.Category ?? NotificationCategory.General, StringComparer.Ordinal)
            .Select(x => new UserNotificationCategoryCount(x.Key, x.Sum(y => y.Total), x.Sum(y => y.Unseen)))
            .OrderBy(x => x.Category, StringComparer.Ordinal)
            .ToList();
    }
}
