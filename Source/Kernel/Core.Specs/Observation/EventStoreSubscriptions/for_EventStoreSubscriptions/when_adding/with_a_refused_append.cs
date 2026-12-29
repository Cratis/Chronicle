// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_refused_append : given.a_service_that_can_add
{
    const string InternalText = "text from an internal exception";
    Exception _error;

    void Establish() =>
        _eventSequence.Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<object>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>())
            .Returns(AppendResult.Failed(CorrelationId.New(), [AppendError.EncryptionKeyFenceUnavailable, InternalText]));

    async Task Because() => _error = await Catch.Exception(() => _service.Add(Request()));

    [Fact] void should_report_that_the_append_was_refused() => _error.ShouldBeOfExactType<EventStoreSubscriptionAppendRefused>();
    [Fact] void should_name_the_known_error() => _error.Message.ShouldContain(nameof(AppendError.EncryptionKeyFenceUnavailable));
    [Fact] void should_not_reveal_the_internal_text() => _error.Message.ShouldNotContain(InternalText);
    [Fact] void should_not_reconcile_the_subscription() =>
        _subscriptionsManager.DidNotReceive().Add(Arg.Any<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>());
}
