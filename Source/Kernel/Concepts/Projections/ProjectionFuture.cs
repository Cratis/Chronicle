// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents a deferred projection operation that could not be resolved immediately due to missing parent data.
/// </summary>
/// <param name="Id">Unique identifier for the future.</param>
/// <param name="ProjectionId">The projection this future belongs to.</param>
/// <param name="Event">The event that triggered this future.</param>
/// <param name="ParentPath">The property path to the parent in the projection hierarchy (e.g., "Configurations").</param>
/// <param name="ChildPath">The property path to the child collection (e.g., "Configurations.Hubs").</param>
/// <param name="IdentifiedByProperty">The property that identifies the child (e.g., "HubId").</param>
/// <param name="ParentIdentifiedByProperty">The property that identifies the parent (e.g., "ConfigurationId").</param>
/// <param name="ParentKey">The value of the parent key from the event (e.g., ConfigurationId value).</param>
/// <param name="Created">When this future was created.</param>
[GenerateSerializer]
[Alias(nameof(ProjectionFuture))]
public record ProjectionFuture(
    ProjectionFutureId Id,
    ProjectionId ProjectionId,
    AppendedEvent Event,
    PropertyPath ParentPath,
    PropertyPath ChildPath,
    PropertyPath IdentifiedByProperty,
    PropertyPath ParentIdentifiedByProperty,
    Key ParentKey,
    DateTimeOffset Created)
{
    /// <summary>
    /// Gets the schema-typed key for the awaited parent, or null when lookup must fall back to the original key.
    /// </summary>
    [Id(9)]
    public string? CanonicalParentKey { get; init; }

    /// <summary>Gets whether the event must be read again from its sequence before resolving the future.</summary>
    [Id(10)]
    public bool IsReference { get; init; }

    /// <summary>Gets the event sequence the event was read from, or null when it is not known.</summary>
    /// <remarks>
    /// A projection can move to another event sequence, where the same sequence number is a different event. It is persisted
    /// for references only: an earlier release still reads the other form and does not know the field.
    /// </remarks>
    [Id(11)]
    public EventSequenceId? EventSequenceId { get; init; }
}
