// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Cluster;

/// <summary>
/// Records that Chronicle created a namespace database, independently of the name binding used to route to it.
/// </summary>
internal sealed class NamespaceDatabaseCreation
{
    /// <summary>Gets or sets the event store name.</summary>
    public string EventStore { get; set; } = string.Empty;

    /// <summary>Gets or sets the namespace name.</summary>
    public string Namespace { get; set; } = string.Empty;

    /// <summary>Gets or sets the exact database name or absolute SQLite file path.</summary>
    public string PhysicalName { get; set; } = string.Empty;

    /// <summary>Gets or sets the token that distinguishes successive creations at the same name.</summary>
    public Guid CreationId { get; set; }
}
