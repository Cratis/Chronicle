// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Identities;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class many_events_for_different_event_source_ids_with_per_event_tags : given.an_event_sequence
{
    List<EventForEventSourceId> _events;
    EventType _eventType;
    JsonObject _eventContext;
    Contracts.Sequences.AppendManyForEventSourcesRequest _command;
    Contracts.Sequences.AppendManyResponse _response;
    AppendedEventWithResult[] _notifications;
    int _callTagEnumerations;
    int _eventTagEnumerations;
    IDisposable _subscription;

    void Establish()
    {
        _eventType = new(Guid.NewGuid().ToString(), EventTypeGeneration.First);
        _eventContext = [];
        _eventSerializer.Serialize(Arg.Any<string>()).Returns(_eventContext);

        _events =
        [
            new EventForEventSourceId(Guid.NewGuid(), "Event1") { Tags = FirstEventTags() },
            new EventForEventSourceId(Guid.NewGuid(), "Event2") { Tags = ["second"] }
        ];

        _eventTypes.HasFor(typeof(string)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(string)).Returns(_eventType);
        _sequences
            .When(_ => _.AppendManyForEventSources(Arg.Any<Contracts.Sequences.AppendManyForEventSourcesRequest>(), CallContext.Default))
            .Do(callInfo => _command = callInfo.Arg<Contracts.Sequences.AppendManyForEventSourcesRequest>());
        _causationManager.GetCurrentChain().Returns(ImmutableList<Causation>.Empty);
        _identityProvider.GetCurrent().Returns(Identity.NotSet);

        _response = new()
        {
            CorrelationId = Guid.NewGuid(),
            SequenceNumbers = [42, 43],
            ConstraintViolations = [],
            Errors = [],
            ConcurrencyViolations = []
        };

        _sequences.AppendManyForEventSources(Arg.Any<Contracts.Sequences.AppendManyForEventSourcesRequest>(), CallContext.Default)
            .Returns(CommandResult<Contracts.Sequences.AppendManyResponse>.Success(Guid.NewGuid(), _response));
        _subscription = _eventSequence.AppendOperations.Subscribe(events => _notifications = events.ToArray());
    }

    async Task Because() => await _eventSequence.AppendMany(_events, tags: CallTags());

    void Destroy() => _subscription.Dispose();

    [Fact] void should_read_call_tags_once() => _callTagEnumerations.ShouldEqual(1);
    [Fact] void should_read_each_events_tags_once() => _eventTagEnumerations.ShouldEqual(1);
    [Fact] void should_send_the_first_events_tags_then_the_call_tags_without_duplicates() => _command.Events.First().Tags.ToArray().ShouldEqual(["first", "shared"]);
    [Fact] void should_send_the_second_events_tags_then_the_same_call_tags() => _command.Events.Last().Tags.ToArray().ShouldEqual(["second", "shared"]);
    [Fact] void should_capture_the_first_events_tags_including_duplicates() => _notifications[0].SubmittedTags.ToArray().ShouldEqual(["first", "shared", "shared"]);
    [Fact] void should_capture_the_second_events_tags_without_tags_from_the_first_event() => _notifications[1].SubmittedTags.ToArray().ShouldEqual(["second", "shared"]);

    IEnumerable<string> FirstEventTags()
    {
        _eventTagEnumerations++;
        yield return "first";
        yield return "shared";
    }

    IEnumerable<string> CallTags()
    {
        yield return ++_callTagEnumerations == 1 ? "shared" : "different";
    }
}
