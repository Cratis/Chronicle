// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches;

/// <summary>
/// Represents a tombstone: a read model instance a rehearsal or branch removed while its origin still has it.
/// </summary>
/// <remarks>
/// The key is identified by its SHA-256 hash so the primary key stays within every provider's index size limit
/// whatever the length of the key.
/// </remarks>
[Table(WellKnownTableNames.BranchTombstones)]
public record BranchTombstoneEntry
{
    /// <summary>
    /// Gets the suffix of the rehearsal or branch.
    /// </summary>
    [StringLength(64)]
    public string Suffix { get; init; } = string.Empty;

    /// <summary>
    /// Gets the read model container as main has it.
    /// </summary>
    [StringLength(200)]
    public string Container { get; init; } = string.Empty;

    /// <summary>
    /// Gets the lowercase hexadecimal SHA-256 hash of the canonical key.
    /// </summary>
    [StringLength(64)]
    public string KeyHash { get; init; } = string.Empty;

    /// <summary>
    /// Gets the canonical key.
    /// </summary>
    public string Key { get; init; } = string.Empty;
}
