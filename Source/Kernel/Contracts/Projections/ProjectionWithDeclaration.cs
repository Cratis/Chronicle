// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Projections;

/// <summary>
/// Represents a projection along with its declaration representation.
/// </summary>
[ProtoContract]
public class ProjectionWithDeclaration
{
    /// <summary>
    /// Gets or sets the identifier of the projection.
    /// </summary>
    [ProtoMember(1)]
    public string Identifier { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the container name of the read model the projection projects to (collection, table, etc.).
    /// </summary>
    [ProtoMember(2)]
    public string ContainerName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the declaration representation of the projection.
    /// </summary>
    [ProtoMember(3)]
    public string Declaration { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets why the projection cannot be shown as a declaration; empty when <see cref="Declaration"/> holds it.
    /// </summary>
    [ProtoMember(4)]
    public string DeclarationUnavailableReason { get; set; } = string.Empty;
}
