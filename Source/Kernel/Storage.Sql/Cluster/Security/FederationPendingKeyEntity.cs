// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security;

/// <summary>
/// The single pending federation key row.
/// </summary>
internal sealed class FederationPendingKeyEntity
{
    /// <summary>
    /// Gets or sets the slot identifier.
    /// </summary>
    [Key]
    [MaxLength(200)]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the purpose of the request.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the key was staged.
    /// </summary>
    public DateTimeOffset StagedAt { get; set; }

    /// <summary>
    /// Gets or sets the identifier used to bind protection to this staging attempt.
    /// </summary>
    public string StagingId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the wrapped private key, excluded from JSON diagnostics.
    /// </summary>
    [JsonIgnore]
    public string ProtectedPrivateKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the installed identity serial, or null before the first enrollment.
    /// </summary>
    public string? IdentitySerial { get; set; }

    /// <summary>
    /// Gets or sets the lease owner, if any.
    /// </summary>
    public string? OperationId { get; set; }

    /// <summary>
    /// Gets or sets when the lease expires.
    /// </summary>
    public DateTimeOffset? LeaseUntil { get; set; }
}
