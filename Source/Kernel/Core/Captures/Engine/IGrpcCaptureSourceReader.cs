// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Defines a system that reads the current items from a gRPC external service for a capture.
/// </summary>
public interface IGrpcCaptureSourceReader
{
    /// <summary>
    /// Call the method a capture names on a gRPC external service and turn what it answers into items.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the capture belongs to.</param>
    /// <param name="externalService">The gRPC <see cref="ExternalServiceDefinition"/> to call.</param>
    /// <param name="route">The capture's route, naming the service and method as <c>package.Service/Method</c>.</param>
    /// <returns>The items the call answered with.</returns>
    Task<IEnumerable<JsonObject>> Read(EventStoreName eventStore, ExternalServiceDefinition externalService, string? route);
}
