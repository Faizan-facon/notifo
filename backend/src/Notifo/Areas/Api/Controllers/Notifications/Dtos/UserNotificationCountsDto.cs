// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Notifo.Domain.UserNotifications;

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

public sealed class UserNotificationCountsDto
{
    /// <summary>
    /// The number of notifications.
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    /// The number of notifications that have not been seen yet.
    /// </summary>
    public int Unseen { get; set; }

    /// <summary>
    /// The counts per category, sorted by name.
    /// </summary>
    public List<UserNotificationCategoryCountDto> Categories { get; set; }

    public static UserNotificationCountsDto FromDomainObject(IReadOnlyList<UserNotificationCategoryCount> source)
    {
        return new UserNotificationCountsDto
        {
            Categories = source.Select(UserNotificationCategoryCountDto.FromDomainObject).ToList(),
            Total = source.Sum(x => x.Total),
            Unseen = source.Sum(x => x.Unseen)
        };
    }
}
