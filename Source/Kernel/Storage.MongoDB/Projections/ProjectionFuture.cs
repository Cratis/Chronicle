// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents the MongoDB document structure for a projection future.
/// </summary>
/// <param name="Id">Unique identifier for the future.</param>
/// <param name="ProjectionId">The projection this future belongs to.</param>
/// <param name="Event">The simplified event representation.</param>
/// <param name="ParentPath">The property path to the parent in the projection hierarchy (e.g., "Configurations").</param>
/// <param name="ChildPath">The property path to the child collection (e.g., "Configurations.Hubs").</param>
/// <param name="IdentifiedByProperty">The property that identifies the child (e.g., "HubId").</param>
/// <param name="ParentIdentifiedByProperty">The property that identifies the parent (e.g., "ConfigurationId").</param>
/// <param name="ParentKey">The value of the parent key from the event (e.g., ConfigurationId value).</param>
/// <param name="Created">When this future was created.</param>
public record ProjectionFuture(
    ProjectionFutureId Id,
    ProjectionId ProjectionId,
    Event Event,
    string ParentPath,
    string ChildPath,
    string IdentifiedByProperty,
    string ParentIdentifiedByProperty,
    object ParentKey,
    DateTimeOffset Created)
{
    /// <summary>The <see cref="State"/> value of a parked future.</summary>
    public const int ParkedState = 1;

    /// <summary>The <see cref="State"/> value of a pending reference.</summary>
    internal const int PendingReferenceState = 2;

    /// <summary>The <see cref="State"/> value of a parked reference.</summary>
    internal const int ParkedReferenceState = 3;

    /// <summary>
    /// Gets the full event context. Absent in documents stored before context was preserved.
    /// </summary>
    [BsonIgnoreIfNull]
    public BsonDocument? Context { get; init; }

    /// <summary>Gets the event sequence a reference was read from. Absent for futures that hold their event.</summary>
    [BsonIgnoreIfNull]
    public string? EventSequence { get; init; }

    /// <summary>Gets the schema-typed key of the awaited parent, when known.</summary>
    [BsonIgnoreIfNull]
    public string? CanonicalParentKey { get; init; }

    /// <summary>
    /// Gets the lifecycle state of the future. Absent for pending futures, including those stored before parking existed.
    /// </summary>
    [BsonIgnoreIfNull]
    public int? State { get; init; }

    /// <summary>Gets when the future was parked, when it is parked.</summary>
    [BsonIgnoreIfNull]
    public DateTimeOffset? ParkedAt { get; init; }

    /// <summary>Gets why the future was parked, when it is parked.</summary>
    [BsonIgnoreIfNull]
    public string? ParkReason { get; init; }

    /// <summary>Gets whether everything that can identify a person was removed from a parked future. Absent for every other future.</summary>
    [BsonIgnoreIfNull]
    public bool? Stripped { get; init; }

    /// <summary>Gets whether a <see cref="State"/> value belongs to a future stored as a reference.</summary>
    /// <param name="state">The stored state.</param>
    /// <returns>True for a pending or parked reference.</returns>
    internal static bool IsReference(int? state) => state is PendingReferenceState or ParkedReferenceState;
}
