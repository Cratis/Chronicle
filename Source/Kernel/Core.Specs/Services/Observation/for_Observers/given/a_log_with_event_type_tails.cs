// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.given;

public class a_log_with_event_type_tails : all_dependencies
{
    protected IEventSequenceStorage _eventSequenceStorage;

    void Establish()
    {
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);
        _failedPartitionsStorage.GetFor(Arg.Any<IEnumerable<Concepts.Observation.ObserverId>>()).Returns(new Concepts.Observation.FailedPartitions());
    }

    protected void LogTail(ulong tail, params (string Type, ulong Tail)[] typeTails)
    {
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>()).Returns(Task.FromResult((EventSequenceNumber)tail));
        _eventSequenceStorage.GetTailSequenceNumbersForEventTypes(Arg.Any<IEnumerable<EventType>>()).Returns(callInfo =>
        {
            var requested = callInfo.Arg<IEnumerable<EventType>>().ToArray();
            IImmutableDictionary<EventType, EventSequenceNumber> result = typeTails
                .Select(_ => (Type: requested.FirstOrDefault(r => r.Id.Value == _.Type), _.Tail))
                .Where(_ => _.Type is not null)
                .ToImmutableDictionary(_ => _.Type!, _ => (EventSequenceNumber)_.Tail);
            return Task.FromResult(result);
        });
    }

    protected void AddObserver(string id, ulong lastHandled, Concepts.Observation.ObserverType type, params string[] eventTypes)
    {
        _definitions.Add(new(
            id,
            eventTypes.Select(_ => new EventType(_, 1)).ToArray(),
            EventSequenceId.Log,
            type,
            Concepts.Observation.ObserverOwner.Client,
            true));
        _states.Add(new ObserverState { Identifier = id, LastHandledEventSequenceNumber = lastHandled });
        _observerDefinitionsStorage.GetAll().Returns(_definitions.ToArray());
        _observerStateStorage.GetAll().Returns(_states.ToArray());
    }

    readonly List<ObserverDefinition> _definitions = [];
    readonly List<ObserverState> _states = [];
}
