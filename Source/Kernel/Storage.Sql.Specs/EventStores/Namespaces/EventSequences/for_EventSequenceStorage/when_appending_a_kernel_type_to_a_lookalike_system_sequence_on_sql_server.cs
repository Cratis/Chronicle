// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage;

/// <summary>
/// Drives the real append path against SQL Server: the command filter decides first, and only an unrefused append reaches storage.
/// The hosted table stands in for the system sequence table.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class when_appending_a_kernel_type_to_a_lookalike_system_sequence_on_sql_server(SqlServerFixture fixture) : Specification
{
    string? _connectionString;
    given.EventSequenceStorageHost? _host;
    CommandResult? _result;
    int _rowsBefore;
    int _rowsAfter;

    async Task Establish()
    {
        _connectionString = await fixture.CreateDatabase();
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _host = given.EventSequenceStorageHost.ForSqlServer(_connectionString, identities, Substitute.For<Chronicle.Storage.EventTypes.IEventTypesStorage>());
        await Store(_host, "client-event", 1);
        _rowsBefore = await Count();
    }

    async Task Because()
    {
        var kernelType = new Sequences.EventType(typeof(EventRevised).GetEventType().Id.Value, 2, false);
        var command = new Sequences.Append("store", "Default", "System\u00AD", "source", "Default", "All", "Default", kernelType, "{}");
        var context = new CommandContext(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues());
        _result = await new Sequences.SystemSequenceAppendCommandFilter().OnExecution(context);
        if (_result is null)
        {
            await Store(_host!, kernelType.Id, 2);
        }

        _rowsAfter = await Count();
    }

    async Task Destroy()
    {
        _host?.Dispose();
        if (_connectionString is not null) await fixture.DropDatabase(_connectionString);
    }

    [Fact] void should_refuse_the_append() => (_result?.IsValid == false).ShouldBeTrue();
    [Fact] void should_leave_the_system_table_unchanged() => _rowsAfter.ShouldEqual(_rowsBefore);

    static Task Store(given.EventSequenceStorageHost host, string eventTypeId, ulong sequenceNumber) =>
        host.Open().Append(
            sequenceNumber,
            EventSourceType.Default,
            EventSourceId.New(),
            EventStreamType.All,
            EventStreamId.Default,
            new Concepts.Events.EventType(eventTypeId, EventTypeGeneration.First),
            CorrelationId.New(),
            [],
            [],
            [],
            DateTimeOffset.UtcNow,
            new Dictionary<EventTypeGeneration, ExpandoObject> { { EventTypeGeneration.First, new ExpandoObject() } },
            new Dictionary<EventTypeGeneration, EventHash>());

    async Task<int> Count()
    {
        await using var context = _host!.CreateContext();
        return await context.Events.CountAsync();
    }
}
