// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_removing;

public class with_a_refused_append : given.a_service_that_can_add
{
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
            .Returns(AppendResult.Failed(CorrelationId.New(), [AppendError.EncryptionKeyFenceUnavailable]));

    async Task Because() => _error = await Catch.Exception(() => _service.Remove(new() { TargetEventStore = Target, SubscriptionIds = ["test-subscription-id"] }));

    [Fact] void should_report_that_the_append_was_refused() => _error.ShouldBeOfExactType<EventStoreSubscriptionAppendRefused>();
    [Fact] void should_not_remove_the_subscription() => _subscriptionsManager.DidNotReceive().Remove(Arg.Any<EventStoreSubscriptionId>());
}
