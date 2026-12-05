// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving_with_a_revision.and_the_record_is_legacy_unversioned;

public abstract class conformance : Specification
{
    ObserverStateStorage _storage;
    VersionedObserverState _legacy;
    ObserverStateSaveResult _first;
    ObserverStateSaveResult _second;
    VersionedObserverState _stored;

    protected abstract Task PrepareDatabase();
    protected abstract NamespaceDbContext CreateContext();

    async Task Establish()
    {
        await PrepareDatabase();
        await using var context = CreateContext();
        context.Observers.Add(new() { Id = "observer" });
        await context.SaveChangesAsync();

        var database = Substitute.For<IDatabase>();
        database.Namespace(EventStoreName.System, EventStoreNamespaceName.Default)
            .Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(), static () => { }));
        _storage = new(EventStoreName.System, EventStoreNamespaceName.Default, database);
        _legacy = await _storage.GetVersioned("observer");
    }

    async Task Because()
    {
        _first = await _storage.Save(_legacy.State with { NextEventSequenceNumber = 42 }, EventSequenceId.Log, _legacy.Revision);
        _second = await _storage.Save(_legacy.State with { NextEventSequenceNumber = 7 }, EventSequenceId.Log, _legacy.Revision);
        _stored = await _storage.GetVersioned("observer");
    }

    [Fact] public void should_read_a_null_revision_as_unversioned() => _legacy.Revision.ShouldEqual(ObserverStateRevision.Unversioned);
    [Fact] public void should_commit_the_first_save_with_a_new_revision() => _first.ShouldEqual(ObserverStateSaveResult.Saved(_stored.Revision));
    [Fact] public void should_reject_the_second_save() => _second.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] public void should_keep_the_first_position() => _stored.State.NextEventSequenceNumber.Value.ShouldEqual(42UL);
}
