// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds.given;

/// <summary>
/// Base for specs that ask a live database which built-in sequence an identifier resolves to.
/// </summary>
public abstract class a_resolution : Specification
{
    /// <summary>Gets the name of the dialect the database speaks: sqlserver, postgresql or sqlite.</summary>
    protected abstract string Dialect { get; }

    /// <summary>
    /// Maps the name used in a spec to the built-in identifier it stands for.
    /// </summary>
    /// <param name="name">The name, or null for no built-in sequence.</param>
    /// <returns>The identifier, or null.</returns>
    protected static string? Expected(string? name) => name switch
    {
        "log" => EventSequenceId.Log.Value,
        "system" => EventSequenceId.System.Value,
        "outbox" => EventSequenceId.Outbox.Value,
        "inbox" => EventSequenceId.Inbox.Value,
        _ => null
    };

    /// <summary>
    /// Opens a connection to the database under test.
    /// </summary>
    /// <returns>An open connection.</returns>
    protected abstract Task<DbConnection> OpenConnection();

    /// <summary>
    /// Resolves an identifier against the database under test.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The built-in identifier it resolves to, or null.</returns>
    protected async Task<string?> Resolve(string id)
    {
        await using var connection = await OpenConnection();
        return (await SqlReservedEventSequenceIds.Resolve(connection, ProviderOf(Dialect), new EventSequenceId(id), ["store"]))?.Value;
    }

    static ReservedDestinationProvider ProviderOf(string dialect) => dialect switch
    {
        "sqlserver" => ReservedDestinationProvider.SqlServer,
        "postgresql" => ReservedDestinationProvider.PostgreSql,
        _ => ReservedDestinationProvider.Sqlite
    };
}
