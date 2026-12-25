// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Projections;
using Orleans.TestKit;

using IObserver = Cratis.Chronicle.Observation.IObserver;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting_in_a_rehearsal;

public class and_one_observer_cannot_be_asked_to_replay : given.a_rehearsal_reading_production_up_to_its_first_event
{
    IObserver _unreachable;
    IObserver _other;
    Exception? _error;

    void Establish()
    {
        var definitions = Substitute.For<IObserverDefinitionsStorage>();
        definitions.GetReplayableObserversForEventTypes(Arg.Any<IEnumerable<EventType>>()).Returns(
        [
            new ObserverDefinition("unreachable", [_eventType], EventSequenceId.Log, ObserverType.Projection, ObserverOwner.Client, true),
            new ObserverDefinition("other", [_eventType], EventSequenceId.Log, ObserverType.Projection, ObserverOwner.Client, true)
        ]);
        _eventStoreStorage.Observers.Returns(definitions);
        var projections = Substitute.For<IProjectionDefinitionsStorage>();
        projections.GetAll().Returns([]);
        _eventStoreStorage.Projections.Returns(projections);

        _unreachable = Substitute.For<IObserver>();
        _unreachable.RequestReplay().Returns(Task.FromException<ReplayRequestOutcome>(new TimeoutException()));
        _other = Substitute.For<IObserver>();
        _silo.AddProbe<IObserver>(identity => identity.ToString().Contains("unreachable") ? _unreachable : _other);
    }

    async Task Because() => _error = await Catch.Exception(async () => await _eventSequence.Redact(3UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_complete_the_redaction() => _error.ShouldBeNull();
    [Fact] async Task should_still_ask_the_other_observer() => await _other.Received(1).RequestReplay();
}
