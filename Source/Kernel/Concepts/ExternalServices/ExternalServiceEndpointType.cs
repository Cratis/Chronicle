// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents the type of endpoint an external service exposes.
/// </summary>
/// <remarks>
/// The set is intentionally open for extension - additional endpoint types (other databases,
/// message brokers, gRPC services, and the like) can be added without changing existing values.
/// </remarks>
public enum ExternalServiceEndpointType
{
    /// <summary>
    /// An HTTP endpoint.
    /// </summary>
    Http = 0,

    /// <summary>
    /// A Microsoft SQL Server database endpoint.
    /// </summary>
    MsSql = 1,

    /// <summary>
    /// A PostgreSQL database endpoint.
    /// </summary>
    PostgreSql = 2,

    /// <summary>
    /// A gRPC endpoint, read by a capture. Its messages are described by the server's reflection, or by a <see cref="GrpcSchema"/> the client supplies. It is configured like an HTTP endpoint:
    /// a URL, the authorization to call it with and headers, which are sent as call metadata.
    /// </summary>
    Grpc = 3
}
