// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using EventSequenceHost = Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given.EventSequenceStorageHost;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator.given;

/// <summary>
/// Hosts one event sequence table on a SQL Server database of its own.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public abstract class a_sql_server_correlation_sequence(SqlServerFixture fixture) : Specification
{
    protected string? _connectionString;
    protected EventSequenceHost? _host;
    protected IEventSequenceStorage _storage = null!;

    async Task Establish()
    {
        _connectionString = await fixture.CreateDatabase();
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _host = EventSequenceHost.ForSqlServer(_connectionString, identities, Substitute.For<Chronicle.Storage.EventTypes.IEventTypesStorage>());
        _storage = _host.Open();
    }

    async Task Destroy()
    {
        _host?.Dispose();
        if (_connectionString is not null) await fixture.DropDatabase(_connectionString);
    }

    protected Task Append(ulong sequenceNumber, CorrelationId correlationId) =>
        _storage.Append(
            sequenceNumber,
            EventSourceType.Default,
            EventSourceId.New(),
            EventStreamType.All,
            EventStreamId.Default,
            new Concepts.Events.EventType("correlation-event", EventTypeGeneration.First),
            correlationId,
            [],
            [],
            [],
            DateTimeOffset.UtcNow,
            new Dictionary<EventTypeGeneration, ExpandoObject> { { EventTypeGeneration.First, new ExpandoObject() } },
            new Dictionary<EventTypeGeneration, EventHash>());

    internal static async Task<bool> Ensure(EventSequenceDbContext context, bool offline, EventSequenceMigrator.SqlServerIndexBuild? build = null)
    {
        EventSequenceMigrator.SqlServerBuildOverride.Value = build;
        try
        {
            return await EventSequenceMigrator.EnsureCorrelationIndex(context, offline, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);
        }
        finally
        {
            EventSequenceMigrator.SqlServerBuildOverride.Value = null;
        }
    }

    protected static async Task<string[]> Catalog(EventSequenceDbContext context, string sql)
    {
        var text = sql.Replace("{table}", context.TableName, StringComparison.Ordinal);
        return await context.Database.SqlQueryRaw<string>(text).ToArrayAsync();
    }
}
