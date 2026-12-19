// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches;

/// <summary>
/// Represents an entry in the branch catalog of a namespace.
/// </summary>
/// <remarks>
/// The entry is identified by the name in upper case together with the identifier, so a rehearsal named in another
/// case is the same entry. Durations are stored as ticks and the fork point as its signed 64-bit representation.
/// </remarks>
[Table(WellKnownTableNames.Branches)]
public record BranchCatalogEntry
{
    /// <summary>
    /// Gets the name in upper case, used to find entries by name.
    /// </summary>
    [StringLength(100)]
    public string NameKey { get; init; } = string.Empty;

    /// <summary>
    /// Gets the identifier supplied by the application.
    /// </summary>
    [StringLength(200)]
    public string BranchId { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name as given.
    /// </summary>
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the numeric kind.
    /// </summary>
    public int Kind { get; init; }

    /// <summary>
    /// Gets the origin: Main or the name of a rehearsal.
    /// </summary>
    [StringLength(100)]
    public string Origin { get; init; } = string.Empty;

    /// <summary>
    /// Gets the fork point as its signed 64-bit representation.
    /// </summary>
    public long ForkPoint { get; init; }

    /// <summary>
    /// Gets the tail of main's event log when the branch was started, as its signed 64-bit representation.
    /// </summary>
    public long MainForkPoint { get; init; }

    /// <summary>
    /// Gets the tags as a JSON array.
    /// </summary>
    public string TagsJson { get; init; } = "[]";

    /// <summary>
    /// Gets the lease duration in ticks, absent for a rehearsal.
    /// </summary>
    public long? LeaseDurationTicks { get; init; }

    /// <summary>
    /// Gets the lease grace period in ticks, absent for a rehearsal.
    /// </summary>
    public long? LeaseGracePeriodTicks { get; init; }

    /// <summary>
    /// Gets the numeric status.
    /// </summary>
    public int Status { get; init; }

    /// <summary>
    /// Gets the physical suffix.
    /// </summary>
    [StringLength(64)]
    public string Suffix { get; init; } = string.Empty;

    /// <summary>
    /// Gets when it was started.
    /// </summary>
    public DateTimeOffset Started { get; init; }

    /// <summary>
    /// Gets when the lease runs out, absent for a rehearsal.
    /// </summary>
    public DateTimeOffset? LeaseExpires { get; init; }

    /// <summary>
    /// Gets when it last changed.
    /// </summary>
    public DateTimeOffset LastChanged { get; init; }

    /// <summary>
    /// Gets a value indicating whether it may be merged into main.
    /// </summary>
    public bool AllowMerge { get; init; }

    /// <summary>
    /// Gets a value indicating whether storage removal is pending.
    /// </summary>
    public bool StorageRemovalPending { get; init; }
}
