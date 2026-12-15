// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

public sealed class MarkAllSeenResultDto
{
    /// <summary>
    /// The number of notifications that have been marked as seen.
    /// </summary>
    public int Updated { get; set; }
}
