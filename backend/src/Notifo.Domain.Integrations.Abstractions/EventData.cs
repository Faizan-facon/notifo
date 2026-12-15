// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using System.Text.Json;

namespace Notifo.Domain.Integrations;

public static class EventData
{
    public static JsonDocument? ParseObject(string? data)
    {
        // The event data is a free-form string, so anything unexpected means "no object", never an exception.
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        var trimmed = data.AsSpan().TrimStart();
        if (trimmed.Length == 0 || trimmed[0] != '{')
        {
            return null;
        }

        try
        {
            var document = JsonDocument.Parse(data);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                return null;
            }

            return document;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? GetString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            // The string contains an invalid escape sequence, for example a lone surrogate.
            return null;
        }
    }
}
