// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1819 // The endpoint is stored as JSON, where a byte[] is base64; there is no non-array shape for it here

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;

/// <summary>
/// Represents how the messages of a gRPC external service are described, as stored.
/// </summary>
public class GrpcSchema
{
    /// <summary>
    /// Gets or sets where the description comes from.
    /// </summary>
    public GrpcSchemaSource Source { get; set; }

    /// <summary>
    /// Gets or sets the serialized file descriptor set supplied by the client.
    /// </summary>
    public byte[]? FileDescriptorSet { get; set; }
}
