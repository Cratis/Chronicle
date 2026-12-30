// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Secrets;

/// <summary>
/// Represents the EF entity for a stored secret.
/// </summary>
public class SecretEntity
{
    /// <summary>
    /// Gets or sets the digest of the scope and the name (primary key).
    /// </summary>
    [Key]
    [MaxLength(64)]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the event store, empty for a global secret.
    /// </summary>
    public string EventStore { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the namespace, empty for a global or an event store secret.
    /// </summary>
    public string Namespace { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the secret.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the encrypted value.
    /// </summary>
    public string ProtectedValue { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the secret was last set.
    /// </summary>
    public DateTimeOffset Modified { get; set; }
}
