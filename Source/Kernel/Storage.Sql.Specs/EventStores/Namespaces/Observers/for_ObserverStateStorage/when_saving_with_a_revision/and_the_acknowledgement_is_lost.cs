// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving_with_a_revision;

public class and_the_acknowledgement_is_lost : given.an_observer_state_storage
{
    readonly Cratis.Chronicle.Storage.Observation.ObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateStorage _writer;
    ObserverStateRevision _before;
    ObserverStateSaveResult _result;
    VersionedObserverState _stored;

    async Task Establish()
    {
        _before = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;
        var options = new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlite(_connection)
            .AddConceptAsSupport().WithoutServiceProviderCaching()
            .AddInterceptors(new LostAcknowledgement())
            .Options;
        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(new(options), static () => { })));
        _writer = new(_eventStore, _namespace, database);
    }

    async Task Because()
    {
        _result = await _writer.Save(_snapshot with { NextEventSequenceNumber = 42 }, EventSequenceId.Log, _before);
        _stored = await _storage.GetVersioned("observer");
    }

    [Fact] void should_report_the_committed_revision() => _result.ShouldEqual(ObserverStateSaveResult.Saved(_stored.Revision));
    [Fact] void should_keep_the_written_snapshot() => _stored.State.NextEventSequenceNumber.Value.ShouldEqual(42UL);

    sealed class LostAcknowledgement : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Acknowledgement lost after saving");
    }
}
