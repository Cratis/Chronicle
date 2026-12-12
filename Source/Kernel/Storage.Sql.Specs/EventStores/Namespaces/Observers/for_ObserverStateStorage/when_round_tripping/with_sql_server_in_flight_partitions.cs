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
public class with_sql_server_in_flight_partitions(SqlServerFixture fixture) : Specification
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
            new() { Identifier = "observer", InFlightPartitions = new HashSet<Key> { "a", "b" } },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");

        (await _storage.Save(
            _saved with { InFlightPartitions = new HashSet<Key> { "b" } },
            EventSequenceId.Log,
            (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _remaining = await _storage.Get("observer");
    }

    [Fact] void should_return_both_marked_partitions() => _saved.InFlightPartitions.ShouldContainOnly((Key)"a", (Key)"b");
    [Fact] void should_return_only_the_remaining_partition() => _remaining.InFlightPartitions.ShouldContainOnly((Key)"b");

    async Task Destroy() => await fixture.QueueDatabaseDrop(_connectionString);

    NamespaceDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<NamespaceDbContext>();
        builder.UseDatabaseFromConnectionString(_connectionString).AddConceptAsSupport().WithoutServiceProviderCaching();
        return new(builder.Options);
    }
}
