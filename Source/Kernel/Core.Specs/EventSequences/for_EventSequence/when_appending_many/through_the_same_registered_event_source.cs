// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventSources;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSources;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class through_the_same_registered_event_source : given.appending_many_events
{
    readonly EventSourceName _name = "ShoppingCart";
    readonly IEventSourcesStorage _eventSources = Substitute.For<IEventSourcesStorage>();
    AppendManyResult _result;

    void Establish()
    {
        _eventSources.Find(_name).Returns(new EventSourceDefinition(_name, string.Empty, EventSourceOwner.Client, ConcurrencyDimensions.None, []));
        _eventStoreStorage.EventSources.Returns(_eventSources);
        _eventSequenceStorage.AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>())
            .Returns(call => Task.FromResult(Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>.Success(
                AppendedEventsFrom(call.Arg<IEnumerable<EventToAppendToStorage>>()))));
    }

    async Task Because() => _result = await _eventSequence.AppendMany(
        _events.Select(@event => @event with { EventSource = _name }),
        CorrelationId.New(),
        [],
        Identity.System,
        new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));

    [Fact] void should_append_all_the_events() => _result.SequenceNumbers.Count().ShouldEqual(_events.Count);
    [Fact] Task should_read_the_definition_once() => _eventSources.Received(1).Find(_name);
}
