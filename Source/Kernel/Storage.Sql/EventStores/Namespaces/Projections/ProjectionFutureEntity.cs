// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections;

/// <summary>
/// Represents a projection future in the database.
/// </summary>
public class ProjectionFutureEntity
{
    /// <summary>
    /// The <see cref="State"/> value of a parked future.
    /// </summary>
    public const int ParkedState = 1;

    /// <summary>The <see cref="State"/> value of a pending reference.</summary>
    internal const int PendingReferenceState = 2;

    /// <summary>The <see cref="State"/> value of a parked reference.</summary>
    internal const int ParkedReferenceState = 3;

    /// <summary>
    /// The <see cref="EventSequenceId"/> value of a parked future whose personal content was removed. A future that holds its event has
    /// no event sequence, so the empty value cannot be mistaken for one.
    /// </summary>
    internal const string StrippedEventSequenceId = "";

    /// <summary>
    /// Gets or sets the unique identifier for the future.
    /// </summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the projection identifier.
    /// </summary>
    public string ProjectionId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the event sequence a reference was read from. Null for futures that hold their event, and <see cref="StrippedEventSequenceId"/> for stripped ones.
    /// </summary>
    public string? EventSequenceId { get; set; }

    /// <summary>
    /// Gets or sets the event sequence number.
    /// </summary>
    public ulong EventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the event type identifier.
    /// </summary>
    public string EventTypeId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the event type generation.
    /// </summary>
    public uint EventTypeGeneration { get; set; }

    /// <summary>
    /// Gets or sets the event source identifier.
    /// </summary>
    public string EventSourceId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the event content as JSON.
    /// </summary>
    public string EventContentJson { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the full event context as JSON. Null for futures stored before context was preserved.
    /// </summary>
    public string? EventContextJson { get; set; }

    /// <summary>
    /// Gets or sets the parent path.
    /// </summary>
    public string ParentPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the child path.
    /// </summary>
    public string ChildPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the identified by property.
    /// </summary>
    public string IdentifiedByProperty { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the parent identified by property.
    /// </summary>
    public string ParentIdentifiedByProperty { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the parent key value as JSON.
    /// </summary>
    public string ParentKeyJson { get; set; } = string.Empty;

    /// <summary>Gets or sets the schema-typed key for the awaited parent, when known.</summary>
    public string? CanonicalParentKey { get; set; }

    /// <summary>Gets or sets the bounded lookup hash of the parent path and canonical key.</summary>
    public string? ParentKeyHash { get; set; }

    /// <summary>
    /// Gets or sets when this future was created.
    /// </summary>
    public DateTimeOffset Created { get; set; }

    /// <summary>
    /// Gets or sets the lifecycle state. Null for pending futures, including those stored before parking existed.
    /// </summary>
    public int? State { get; set; }

    /// <summary>
    /// Gets or sets when the future was parked, when it is parked.
    /// </summary>
    public DateTimeOffset? ParkedAt { get; set; }

    /// <summary>
    /// Gets or sets why the future was parked, when it is parked.
    /// </summary>
    public string? ParkReason { get; set; }

    /// <summary>Gets whether a <see cref="State"/> value belongs to a future stored as a reference.</summary>
    /// <param name="state">The stored state.</param>
    /// <returns>True for a pending or parked reference.</returns>
    internal static bool IsReference(int? state) => state is PendingReferenceState or ParkedReferenceState;
}
