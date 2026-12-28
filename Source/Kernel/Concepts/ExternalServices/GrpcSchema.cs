// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1819 // protobuf and MongoDB map a byte[] property to their binary type; there is no non-array shape for it here

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents how the kernel learns the messages of a gRPC external service.
/// </summary>
/// <param name="Source">Where the description comes from.</param>
/// <param name="FileDescriptorSet">The serialized 'google.protobuf.FileDescriptorSet' of the service and its imports, for <see cref="GrpcSchemaSource.Descriptor"/>.</param>
public record GrpcSchema(GrpcSchemaSource Source = GrpcSchemaSource.Reflection, byte[]? FileDescriptorSet = default)
{
    /// <summary>
    /// Gets the schema a definition without one has: ask the server by reflection.
    /// </summary>
    public static readonly GrpcSchema Reflection = new();

    /// <summary>
    /// Gets a value indicating whether the client supplied the description, so the server is not asked.
    /// </summary>
    public bool IsDescriptor => Source == GrpcSchemaSource.Descriptor;

    /// <inheritdoc/>
    public virtual bool Equals(GrpcSchema? other) =>
        other is not null &&
        Source == other.Source &&
        (FileDescriptorSet ?? []).AsSpan().SequenceEqual(other.FileDescriptorSet ?? []);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Source, (FileDescriptorSet ?? []).Length);
}
