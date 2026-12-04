// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Reflection;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Represents the SQL implementation of <see cref="IReservedEventSequenceIds"/>.
/// </summary>
/// <param name="database">The <see cref="IDatabase"/> used to ask the database how it resolves names.</param>
public class SqlReservedEventSequenceIds(IDatabase database) : IReservedEventSequenceIds
{
    /// <summary>Number of canonical names compared in one statement, keeping the parameter count far below the provider limits.</summary>
    const int CandidatesPerStatement = 400;

    /// <summary>Created by EF Core for migrations (see SqlDatabaseCatalog.MigrationHistory).</summary>
    const string MigrationsHistoryTable = "__EFMigrationsHistory";

    /// <summary>Derived per event sequence by UniqueConstraintsStorage ("{eventSequenceId}_{constraint}_constraint").</summary>
    const string ConstraintSuffix = "_constraint";

    /// <summary>Derived per event sequence by UniqueConstraintsStorage ("{eventSequenceId}_{constraint}_constraint_values").</summary>
    const string ConstraintValuesSuffix = "_constraint_values";

    static readonly HashSet<string> _names = new(
        typeof(WellKnownTableNames)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(_ => _.IsLiteral && _.FieldType == typeof(string))
            .Select(_ => (string)_.GetRawConstantValue()!)
            .Append(EventSequenceMigrator.NamedTagsTable)
            .Append(MigrationsHistoryTable),
        StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsReserved(EventSequenceId eventSequenceId)
    {
        var value = eventSequenceId.Value;
        return _names.Contains(value) ||
            value.EndsWith(ConstraintSuffix, StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith(ConstraintValuesSuffix, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public async Task<EventSequenceId?> WellKnownDestinationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId)
    {
        var sources = await InboxSources(eventStore);
        if (IsExactKernelId(eventSequenceId.Value, sources)) return null;

        await using var scope = await database.Namespace(eventStore, @namespace);
        var facade = scope.DbContext.Database;
        var provider = facade switch
        {
            var f when f.IsSqlServer() => ReservedDestinationProvider.SqlServer,
            var f when f.IsNpgsql() => ReservedDestinationProvider.PostgreSql,
            _ => ReservedDestinationProvider.Sqlite
        };
        var connection = facade.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            return await Resolve(connection, provider, eventSequenceId, sources);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    /// <summary>
    /// Asks the database, on an open connection, which built-in sequence an identifier resolves to.
    /// </summary>
    /// <param name="connection">An open <see cref="DbConnection"/> to the namespace database.</param>
    /// <param name="provider">The <see cref="ReservedDestinationProvider"/> the connection is for.</param>
    /// <param name="eventSequenceId">The identifier to resolve.</param>
    /// <param name="inboxSources">The event store names whose canonical inbox identifiers (the inbox prefix followed by the name) are compared in full.</param>
    /// <returns>The built-in <see cref="EventSequenceId"/> it resolves to, or null.</returns>
    /// <exception cref="UnexpectedReservedDestinationAnswer">The database answered with something that is not a known code.</exception>
    /// <remarks>Every name, including the one used in OBJECT_ID, is a parameter; the statement text only holds literals and parameter positions.</remarks>
    internal static async Task<EventSequenceId?> Resolve(DbConnection connection, ReservedDestinationProvider provider, EventSequenceId eventSequenceId, IEnumerable<string> inboxSources)
    {
        var candidates = new List<(string Name, int Code, bool Prefix)>
        {
            (EventSequenceId.Log.Value, 1, false),
            (EventSequenceId.System.Value, 2, false),
            (EventSequenceId.Outbox.Value, 3, false),
            (EventSequenceId.Inbox.Value, 4, false)
        };

        // An identifier that only matches the inbox prefix under the database comparison (different case or accents) can never be a real inbox name.
        if (!eventSequenceId.Value.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal)) candidates.Add((EventSequenceId.InboxPrefix, 4, true));
        candidates.AddRange(inboxSources.Select(_ => ($"{EventSequenceId.InboxPrefix}{_}", 4, false)));
        foreach (var chunk in candidates.Chunk(CandidatesPerStatement))
        {
            await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The statement text holds only literals and parameter positions; every name is a parameter.
            command.CommandText = BuildQuery(provider, chunk.Length, chunk.Select(_ => (_.Code, _.Prefix)).ToArray());
#pragma warning restore CA2100
            AddParameter(command, "id", eventSequenceId.Value);
            for (var i = 0; i < chunk.Length; i++) AddParameter(command, $"c{i}", chunk[i].Name);
            var answer = await command.ExecuteScalarAsync();
            var destination = answer switch
            {
                null or DBNull => throw new UnexpectedReservedDestinationAnswer("no value"),
                int or long or short or byte or decimal => Interpret(Convert.ToInt32(answer)),
                _ => throw new UnexpectedReservedDestinationAnswer($"a value of type {answer.GetType().Name}")
            };
            if (destination is not null) return destination;
        }

        return null;
    }

    /// <summary>
    /// Determines whether an identifier is exactly one of the fixed built-in identifiers (event log, system, outbox or the virtual inbox).
    /// </summary>
    /// <param name="value">The identifier.</param>
    /// <returns>True when it equals one of them ordinally.</returns>
    internal static bool IsFixedKernelId(string value) =>
        string.Equals(value, EventSequenceId.Log.Value, StringComparison.Ordinal) ||
        string.Equals(value, EventSequenceId.System.Value, StringComparison.Ordinal) ||
        string.Equals(value, EventSequenceId.Outbox.Value, StringComparison.Ordinal) ||
        string.Equals(value, EventSequenceId.Inbox.Value, StringComparison.Ordinal);

    /// <summary>Table names resolve by the catalog collation; shared state and closed stream rows compare by the database collation; the object lookup is a second signal once the table exists. A contained database keeps these apart.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="count">The number of candidates.</param>
    /// <param name="codes">The answer code per candidate, and whether it compares the leading characters only.</param>
    /// <returns>The statement text.</returns>
    static string BuildQuery(ReservedDestinationProvider provider, int count, (int Code, bool Prefix)[] codes)
    {
        var builder = new System.Text.StringBuilder("SELECT CASE ");
        for (var i = 0; i < count; i++)
        {
            var name = $"@c{i}";
            var predicate = codes[i].Prefix ? PrefixPredicate(provider, name) : FullPredicate(provider, name);
            builder.Append("WHEN ").Append(predicate).Append(" THEN ").Append(codes[i].Code.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
        }

        return builder.Append("ELSE 0 END").ToString();
    }

    static bool IsExactKernelId(string value, IEnumerable<string> inboxSources) =>
        IsFixedKernelId(value) ||
        (value.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal) &&
            inboxSources.Contains(value[EventSequenceId.InboxPrefix.Length..], StringComparer.Ordinal));

    static string FullPredicate(ReservedDestinationProvider provider, string name) => provider switch
            {
                ReservedDestinationProvider.SqlServer =>
                    $"(@id COLLATE CATALOG_DEFAULT = {name} COLLATE CATALOG_DEFAULT OR @id COLLATE DATABASE_DEFAULT = {name} COLLATE DATABASE_DEFAULT OR " +
                    $"(OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) IS NOT NULL AND OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME({name}))))",
                ReservedDestinationProvider.PostgreSql => $"@id::name = {name}::name",
                _ => $"@id = {name} COLLATE NOCASE"
            };

    static string PrefixPredicate(ReservedDestinationProvider provider, string name) => provider switch
    {
        ReservedDestinationProvider.SqlServer =>
            $"(LEFT(@id, LEN({name})) COLLATE CATALOG_DEFAULT = {name} COLLATE CATALOG_DEFAULT OR LEFT(@id, LEN({name})) COLLATE DATABASE_DEFAULT = {name} COLLATE DATABASE_DEFAULT)",
        ReservedDestinationProvider.PostgreSql => $"LEFT(@id, LENGTH({name}))::name = {name}::name",
        _ => $"SUBSTR(@id, 1, LENGTH({name})) = {name} COLLATE NOCASE"
    };

    static EventSequenceId? Interpret(int code) => code switch
    {
        0 => null,
        1 => EventSequenceId.Log,
        2 => EventSequenceId.System,
        3 => EventSequenceId.Outbox,
        4 => EventSequenceId.Inbox,
        _ => throw new UnexpectedReservedDestinationAnswer($"the code {code}")
    };

    static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    async Task<IReadOnlyList<string>> InboxSources(EventStoreName eventStore)
    {
        await using var scope = await database.Cluster();
        var names = await scope.DbContext.EventStores.Select(_ => _.Name).ToListAsync();
        if (!names.Contains(eventStore.Value, StringComparer.Ordinal)) names.Add(eventStore.Value);
        return names;
    }
}
