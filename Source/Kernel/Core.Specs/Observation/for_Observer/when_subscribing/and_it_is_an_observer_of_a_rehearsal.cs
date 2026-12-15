// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

/// <summary>
/// The rehearsal Staging appended its first event when production's tail was 41. Its event log reads production's events
/// up to there as copies, which never change anything live, so an observer that is not replaying starts after them.
/// </summary>
public class and_it_is_an_observer_of_a_rehearsal : given.an_observer_under_a_mismatching_key
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");

    protected override ObserverKey _observerKey => new(_observerId, "shop", _rehearsal.ScopedNamespace, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        var catalog = Substitute.For<IBranchCatalog>();
        catalog.TryAdmitRehearsalObserver("staging", Arg.Any<Guid>()).Returns(true);
        silo.AddProbe(_ => catalog);
    }

    void Establish()
    {
        var eventLog = Substitute.For<IBranchEventSequenceStorage>();
        eventLog.GetForkPoint().Returns(new EventSequenceNumber(41UL));
        _eventStoreNamespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(eventLog);
        _persistedStateStorage!.PersistedState = _persistedStateStorage.PersistedState with { NextEventSequenceNumber = 3UL };
    }

    Task Because() => _observer.Subscribe<ObserverSubscriber>(ObserverType.Projection, [], SiloAddress.Zero);

    [Fact] void should_start_after_production_s_events() => _persistedStateStorage!.PersistedState.NextEventSequenceNumber.ShouldEqual<EventSequenceNumber>(42UL);
}
