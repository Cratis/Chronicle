// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

[Collection(SqlServerCollection.Name)]
public class with_sql_server_partition_repairs(SqlServerFixture fixture) : Specification
{
    static readonly PartitionRepairState _selected = new("a", PartitionRepairReason.Requested, PartitionRepairScope.Partition, new(42UL, true, [new("chosen", 2U)]), new(7));
    static readonly PartitionRepairState _everything = new("b", PartitionRepairReason.ContentChanged, PartitionRepairScope.Partition, null, new(8));

    string _connectionString;
    ObserverStateStorage _storage;
    Observation.ObserverState _saved;
    Observation.ObserverState _remaining;

    async Task Establish()
    {
        _connectionString = await fixture.CreateDatabase();
        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(CreateContext(), () => { })));
        _storage = new(EventStoreName.System, EventStoreNamespaceName.Default, database);
    }

    async Task Because()
    {
        (await _storage.Save(
            new() { Identifier = "observer", PartitionRepairs = [_selected, _everything] },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");

        (await _storage.Save(
            _saved with { PartitionRepairs = [_everything] },
            EventSequenceId.Log,
            (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _remaining = await _storage.Get("observer");
    }

    [Fact] void should_return_both_requests_in_order() => _saved.PartitionRepairs.Select(_ => (string)_.Partition.Value).ShouldEqual(["a", "b"]);
    [Fact] void should_return_the_requested_position() => _saved.PartitionRepairs[0].Coverage.Through.ShouldEqual(_selected.Coverage.Through);
    [Fact] void should_return_the_requested_event_types() => _saved.PartitionRepairs[0].Coverage.EventTypes.ShouldEqual(_selected.Coverage.EventTypes);
    [Fact] void should_return_when_it_was_requested() => _saved.PartitionRepairs[0].RequestedAt.ShouldEqual(_selected.RequestedAt);
    [Fact] void should_return_only_the_remaining_request() => _remaining.PartitionRepairs.Single().Partition.Value.ShouldEqual("b");

    async Task Destroy() => await fixture.QueueDatabaseDrop(_connectionString);

    NamespaceDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<NamespaceDbContext>();
        builder.UseDatabaseFromConnectionString(_connectionString).AddConceptAsSupport().WithoutServiceProviderCaching();
        return new(builder.Options);
    }
}
