// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1819 // protobuf and MongoDB map a byte[] property to their binary type; there is no non-array shape for it here

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents how the kernel learns the messages of a gRPC external service: by reflection or from a descriptor set the client supplies.
/// </summary>
[ProtoContract]
public class GrpcSchema
{
    /// <summary>
    /// Gets or sets where the description of the service comes from. Unset is <see cref="GrpcSchemaSource.Reflection"/>.
    /// </summary>
    [ProtoMember(1)]
    public GrpcSchemaSource Source { get; set; }

    /// <summary>
    /// Gets or sets the serialized 'google.protobuf.FileDescriptorSet' describing the service and everything it imports,
    /// as 'protoc --descriptor_set_out --include_imports' writes it. Read only when <see cref="Source"/> is <see cref="GrpcSchemaSource.Descriptor"/>.
    /// </summary>
    [ProtoMember(2)]
    public byte[] FileDescriptorSet { get; set; } = [];
}
