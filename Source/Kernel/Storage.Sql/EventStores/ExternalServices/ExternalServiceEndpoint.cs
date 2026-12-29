// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;

/// <summary>
/// Represents the SQL representation of an external service endpoint.
/// </summary>
public class ExternalServiceEndpoint
{
    /// <summary>
    /// Gets or sets the <see cref="ExternalServiceEndpointType"/>.
    /// </summary>
    public ExternalServiceEndpointType Type { get; set; }

    /// <summary>
    /// Gets or sets the HTTP configuration.
    /// </summary>
    public HttpEndpointConfiguration? Http { get; set; }

    /// <summary>
    /// Gets or sets the database configuration.
    /// </summary>
    public DatabaseEndpointConfiguration? Database { get; set; }

    /// <summary>
    /// Gets or sets how the messages of a gRPC endpoint are described.
    /// </summary>
    public GrpcSchema? Schema { get; set; }

    /// <summary>
    /// Gets or sets how state is written to the external service.
    /// </summary>
    public ExternalServiceWrites? Writes { get; set; }
}
