// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Identities;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class known_event : given.an_event_sequence
{
    EventSourceId _eventSourceId;
    string _event;
    EventType _eventType;
    Contracts.Sequences.AppendRequest _command;
    JsonObject _eventContext;
    IEnumerable<Causation> _causation;
    Identity _causedBy;
    ConcurrencyScope _scope;
    Contracts.Sequences.AppendResponse _response;
    AppendResult _result;
    AppendedEventWithResult _notification;
    IDisposable _subscription;

    void Establish()
    {
        _eventSourceId = Guid.NewGuid();
        _event = "Actual event";
        _eventType = new(Guid.NewGuid().ToString(), EventTypeGeneration.First);

        _eventContext = [];
        _eventSerializer.Serialize(_event).Returns(_eventContext);

        _causation =
        [
            new Causation(DateTimeOffset.UtcNow, Guid.NewGuid().ToString(), new Dictionary<string, string> { { "key", "42" } })
        ];

        _causedBy = new("Subject", "Name", "UserName", new("BehalfOf_Subject", "BehalfOf_Name", "BehalfOf_UserName"));
        _scope = new(42UL, _eventSourceId);

        _eventTypes.HasFor(typeof(string)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(string)).Returns(_eventType);
        _sequences
            .When(_ => _.Append(Arg.Any<Contracts.Sequences.AppendRequest>(), CallContext.Default))
            .Do(callInfo => _command = callInfo.Arg<Contracts.Sequences.AppendRequest>());
        _causationManager.GetCurrentChain().Returns(_causation.ToImmutableList());
        _concurrencyScopeStrategy.GetScope(_eventSourceId, EventStreamType.All, EventStreamId.Default, EventSourceType.Default, default).Returns(Task.FromResult(_scope));
        _identityProvider.GetCurrent().Returns(_causedBy);

        _response = new()
        {
            CorrelationId = Guid.NewGuid(),
            SequenceNumber = 42,
            ConstraintViolations = [],
            Errors = []
        };

        _sequences.Append(Arg.Any<Contracts.Sequences.AppendRequest>(), CallContext.Default)
            .Returns(CommandResult<Contracts.Sequences.AppendResponse>.Success(Guid.NewGuid(), _response));
        _subscription = _eventSequence.AppendOperations.Subscribe(events => _notification = events.Single());
    }

    async Task Because() => _result = await _eventSequence.Append(_eventSourceId, _event);

    void Destroy() => _subscription.Dispose();

    [Fact] void should_capture_an_empty_list_when_no_tags_were_submitted() => _notification.SubmittedTags.ToArray().ShouldBeEmpty();
    [Fact] void should_append_event() => _command.ShouldNotBeNull();
    [Fact] void should_append_event_with_correct_event_source_id() => _command.EventSourceId.ShouldEqual(_eventSourceId.Value);
    [Fact] void should_append_with_default_source_type() => _command.EventSourceType.ShouldEqual(EventSourceType.Default.Value);
    [Fact] void should_append_with_all_stream_type() => _command.EventStreamType.ShouldEqual(EventStreamType.All.Value);
    [Fact] void should_append_with_default_stream_id() => _command.EventStreamId.ShouldEqual(EventStreamId.Default);
    [Fact] void should_append_event_with_correct_event_type() => _command.EventType.ToClient().ShouldEqual(_eventType);
    [Fact] void should_carry_the_appended_event_type_on_the_result() => _result.EventTypes.ShouldContain(_eventType);
    [Fact] void should_append_event_with_correct_event() => _command.Content.ShouldEqual(_eventContext.ToJsonString());
    [Fact] void should_append_event_with_correct_causations() => _command.Causation.ToClient().ShouldEqual(_causation);
    [Fact] void should_append_event_with_correct_caused_by() => _command.CausedBy.ToClient().ShouldEqual(_causedBy);
    [Fact] void should_append_event_with_strategy_concurrency_scope() => _command.ConcurrencyScope.SequenceNumber.ShouldEqual((ulong)_scope.SequenceNumber);
}
