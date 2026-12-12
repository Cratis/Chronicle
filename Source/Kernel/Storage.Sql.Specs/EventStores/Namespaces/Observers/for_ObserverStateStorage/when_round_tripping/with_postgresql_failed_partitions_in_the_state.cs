// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

[Collection(PostgreSqlCollection.Name)]
public class with_postgresql_failed_partitions_in_the_state(PostgreSqlFixture fixture) : Specification
{
    string _connectionString;
    ObserverStateStorage _storage;
    Observation.ObserverState _restored;
    ObserverInitialization _initialization;
    int _columnCount;

    async Task Establish()
    {
        _connectionString = await fixture.CreateMigratedDatabase<NamespaceDbContext>();

        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(CreateContext(), () => { })));
        _storage = new(EventStoreName.System, EventStoreNamespaceName.Default, database);
    }

    async Task Because()
    {
        (await _storage.Save(
            new()
            {
                Identifier = "observer",
                FailedPartitions = [new() { ObserverId = "observer", Partition = "partition", IsQuarantined = true }],
                FailedPartitionCount = 1,
                Initialization = new(ObserverInitializationState.NotInitialized, ["unfinished job", "unsettled handover"])
            },
            Concepts.EventSequences.EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _restored = await _storage.Get("observer");
        _initialization = _restored.Initialization;
        await using var context = CreateContext();
        ObserverId id = "observer";
        _columnCount = (await context.Observers.AsNoTracking().SingleAsync(o => o.Id == id)).FailedPartitions.Count();
    }

    [Fact] void should_keep_initialization() => _initialization.State.ShouldEqual(ObserverInitializationState.NotInitialized);
    [Fact] void should_keep_every_refusal_reason() => _initialization.RefusalReasons.ShouldEqual("unfinished job", "unsettled handover");
    [Fact] void should_not_return_failed_partitions() => _restored.FailedPartitions.ShouldBeEmpty();
    [Fact] void should_keep_the_count() => _restored.FailedPartitionCount.Value.ShouldEqual(1);
    [Fact] void should_write_an_empty_list() => _columnCount.ShouldEqual(0);

    async Task Destroy() => await fixture.DropDatabase(_connectionString);

    NamespaceDbContext CreateContext() => new(SpecDbContextOptions.Kernel<NamespaceDbContext>(_connectionString));
}
