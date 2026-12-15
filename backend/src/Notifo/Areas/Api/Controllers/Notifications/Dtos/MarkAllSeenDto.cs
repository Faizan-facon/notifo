// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Notifo.Areas.Api.OpenApi;

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

[OpenApiRequest]
public sealed class MarkAllSeenDto
{
    /// <summary>
    /// Only mark notifications of this category. "general" also matches notifications without a category.
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// The channel over which the notifications have been seen.
    /// </summary>
    public string? Channel { get; set; }
}
