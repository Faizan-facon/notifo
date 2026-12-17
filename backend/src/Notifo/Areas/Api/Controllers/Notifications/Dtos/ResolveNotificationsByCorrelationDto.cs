// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using System.ComponentModel.DataAnnotations;
using Notifo.Areas.Api.OpenApi;

namespace Notifo.Areas.Api.Controllers.Notifications.Dtos;

[OpenApiRequest]
public sealed class ResolveNotificationsByCorrelationDto
{
    /// <summary>
    /// The correlation ID to match notifications against.
    /// </summary>
    [Required]
    public string CorrelationId { get; set; }

    /// <summary>
    /// Optional list of user IDs to restrict resolution to. When omitted or null, all matching users in the app are resolved. An empty list resolves nothing.
    /// </summary>
    public string[]? UserIds { get; set; }

    /// <summary>
    /// The optional channel that is recorded as the source of the tracking, for example web.
    /// </summary>
    public string? Channel { get; set; }
}
