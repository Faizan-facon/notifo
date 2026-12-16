// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

public sealed class ResolveNotificationsResultDto
{
    /// <summary>
    /// The number of notifications that were updated as seen and confirmed.
    /// </summary>
    public int Updated { get; set; }
}
