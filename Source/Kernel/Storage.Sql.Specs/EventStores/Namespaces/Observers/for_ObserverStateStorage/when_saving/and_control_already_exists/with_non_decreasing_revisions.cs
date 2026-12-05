// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving.and_control_already_exists;

public class with_non_decreasing_revisions : given.an_observer_state_storage
{
    ObserverTypeSetControl _control;
    KernelObserverState _sameRevision;
    KernelObserverState _nextRevision;

    async Task Establish()
    {
        _control = new(new(7), new("reactor-subscriber", ObserverFilters.None), new Dictionary<EventTypeId, ObserverTypeSetMember>(), []);
        (await _storage.Save(new() { Identifier = "observer", TypeSetControl = _control }, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
    }

    async Task Because()
    {
        var updated = _control with { Registrations = [new("connection-new", null, [], EventGenerationDelivery.Pinned)] };
        (await _storage.Save(new() { Identifier = "observer", TypeSetControl = updated }, Concepts.EventSequences.EventSequenceId.Log, (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _sameRevision = await _storage.Get("observer");
        (await _storage.Save(new() { Identifier = "observer", TypeSetControl = updated with { Revision = new(8) } }, Concepts.EventSequences.EventSequenceId.Log, (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _nextRevision = await _storage.Get("observer");
    }

    [Fact] void should_allow_capability_changes_without_advancing_membership() => _sameRevision.TypeSetControl.Registrations.Single().ConnectionId.Value.ShouldEqual("connection-new");
    [Fact] void should_keep_the_unchanged_revision() => _sameRevision.TypeSetControl.Revision.Value.ShouldEqual(7);
    [Fact] void should_allow_a_newer_membership_revision() => _nextRevision.TypeSetControl.Revision.Value.ShouldEqual(8);
}
