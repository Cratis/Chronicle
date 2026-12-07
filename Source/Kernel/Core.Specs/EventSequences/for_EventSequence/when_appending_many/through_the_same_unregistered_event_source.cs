// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventSources;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSources;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class through_the_same_unregistered_event_source : given.appending_many_events
{
    readonly EventSourceName _name = "Nope";
    readonly IEventSourcesStorage _eventSources = Substitute.For<IEventSourcesStorage>();
    AppendManyResult _result;

    void Establish()
    {
        _eventSources.Find(_name).Returns((EventSourceDefinition?)null);
        _eventStoreStorage.EventSources.Returns(_eventSources);
    }

    async Task Because() => _result = await _eventSequence.AppendMany(
        _events.Select(@event => @event with { EventSource = _name }),
        CorrelationId.New(),
        [],
        Identity.System,
        new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));

    [Fact] void should_report_each_event_as_unknown() => _result.Errors
        .Count(error => error.Value.StartsWith(EventSourceResolution.UnknownEventSource + ":", StringComparison.Ordinal))
        .ShouldEqual(_events.Count);
    [Fact] Task should_not_append_any_events() => _eventSequenceStorage.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>());
    [Fact] Task should_read_the_missing_definition_once() => _eventSources.Received(1).Find(_name);
}
