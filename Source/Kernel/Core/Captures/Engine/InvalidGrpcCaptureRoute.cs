// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The exception that is thrown when the route of a capture on a gRPC external service does not name a service and a method.
/// </summary>
/// <param name="externalService">The name of the external service the capture references.</param>
/// <param name="route">The route that was given.</param>
public class InvalidGrpcCaptureRoute(string externalService, string? route)
    : Exception($"The capture route '{route}' for the gRPC external service '{externalService}' must name a service and a method, e.g. 'package.Service/Method'.");
