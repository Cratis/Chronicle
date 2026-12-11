// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents the method a capture reads from a gRPC external service, written as the capture's route:
/// <c>package.Service/Method</c>, optionally with a leading slash as it appears on the wire.
/// </summary>
/// <param name="Service">The fully qualified name of the gRPC service, e.g. <c>spectrum.Parameters</c>.</param>
/// <param name="Method">The name of the method on the service.</param>
public record GrpcCaptureRoute(string Service, string Method)
{
    /// <summary>
    /// Gets the full method name as it is called on the wire.
    /// </summary>
    public string FullName => $"/{Service}/{Method}";

    /// <summary>
    /// Parse a capture route into the gRPC service and method it names.
    /// </summary>
    /// <param name="externalService">The name of the external service, for the error message.</param>
    /// <param name="route">The route to parse.</param>
    /// <returns>The parsed <see cref="GrpcCaptureRoute"/>.</returns>
    /// <exception cref="InvalidGrpcCaptureRoute">The route is not of the form <c>package.Service/Method</c>.</exception>
    public static GrpcCaptureRoute Parse(string externalService, string? route)
    {
        if (!TryParse(route, out var parsed))
        {
            throw new InvalidGrpcCaptureRoute(externalService, route);
        }

        return parsed;
    }

    /// <summary>
    /// Try to parse a capture route into the gRPC service and method it names.
    /// </summary>
    /// <param name="route">The route to parse.</param>
    /// <param name="parsed">The parsed route when successful.</param>
    /// <returns>True when the route names a service and a method, false otherwise.</returns>
    public static bool TryParse(string? route, out GrpcCaptureRoute parsed)
    {
        parsed = default!;
        var parts = (route ?? string.Empty).Trim().TrimStart('/').Split('/');
        if (parts.Length != 2 || !IsName(parts[0]) || !IsName(parts[1]) || parts[1].Contains('.'))
        {
            return false;
        }

        parsed = new(parts[0], parts[1]);
        return true;
    }

    static bool IsName(string value) =>
        value.Length > 0 && value.All(character => char.IsLetterOrDigit(character) || character is '_' or '.') && !value.StartsWith('.') && !value.EndsWith('.');
}
