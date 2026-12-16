// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

[Collection(SqlServerCollection.Name)]
public class with_sql_server_held_back_deliveries(SqlServerFixture fixture) : Specification
{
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
            new() { Identifier = "observer", HeldBackDeliveries = new[] { new HeldBackPartition("a", 10UL, 12UL), new HeldBackPartition("b", 11UL, 11UL) } },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");

        (await _storage.Save(
            _saved with { HeldBackDeliveries = new[] { new HeldBackPartition("b", 11UL, 11UL) } },
            EventSequenceId.Log,
            (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _remaining = await _storage.Get("observer");
    }

    [Fact] void should_return_both_held_back_partitions() => _saved.HeldBackDeliveries.Select(_ => ((string)_.Partition.Value, (ulong)_.First.Value, (ulong)_.Last.Value)).ShouldContainOnly(("a", 10UL, 12UL), ("b", 11UL, 11UL));
    [Fact] void should_return_only_the_remaining_held_back_partition() => _remaining.HeldBackDeliveries.Select(_ => ((string)_.Partition.Value, (ulong)_.First.Value, (ulong)_.Last.Value)).ShouldContainOnly(("b", 11UL, 11UL));

    async Task Destroy() => await fixture.QueueDatabaseDrop(_connectionString);

    NamespaceDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<NamespaceDbContext>();
        builder.UseDatabaseFromConnectionString(_connectionString).AddConceptAsSupport().WithoutServiceProviderCaching();
        return new(builder.Options);
    }
}
