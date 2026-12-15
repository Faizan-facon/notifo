// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Notifo.Domain.UserNotifications;
using Notifo.Infrastructure.Reflection;

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

public sealed class UserNotificationCategoryCountDto
{
    /// <summary>
    /// The category name.
    /// </summary>
    public string Category { get; set; }

    /// <summary>
    /// The number of notifications.
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    /// The number of notifications that have not been seen yet.
    /// </summary>
    public int Unseen { get; set; }

    public static UserNotificationCategoryCountDto FromDomainObject(UserNotificationCategoryCount source)
    {
        return SimpleMapper.Map(source, new UserNotificationCategoryCountDto());
    }
}
