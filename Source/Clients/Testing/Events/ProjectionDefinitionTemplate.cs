// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Stores a wire definition and returns independently mutable copies.
/// </summary>
internal sealed class ProjectionDefinitionTemplate
{
    readonly byte[] _definition;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProjectionDefinitionTemplate"/> class.
    /// </summary>
    /// <param name="definition">The definition to capture.</param>
    internal ProjectionDefinitionTemplate(ProjectionDefinition definition)
    {
        using var stream = new MemoryStream();
        ProtoBuf.Serializer.Serialize(stream, definition);
        _definition = stream.ToArray();
    }

    /// <summary>
    /// Deserializes a copy without exposing the cached bytes.
    /// </summary>
    /// <returns>The copied definition.</returns>
    internal ProjectionDefinition Copy()
    {
        using var stream = new MemoryStream(_definition, writable: false);
        return ProtoBuf.Serializer.Deserialize<ProjectionDefinition>(stream);
    }
}
