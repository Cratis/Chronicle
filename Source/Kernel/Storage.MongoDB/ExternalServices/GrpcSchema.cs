// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1819 // protobuf and MongoDB map a byte[] property to their binary type; there is no non-array shape for it here

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Storage.MongoDB.ExternalServices;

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
