// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_replay_of_already_forwarded_history : given.a_subscriber_with_events
{
    readonly Concepts.Observation.ReplayEpoch _replay = Guid.NewGuid();
    readonly Concepts.Observation.ReplayEpoch _otherReplay = Guid.NewGuid();
    List<IdempotencyKey> _forwardedKeys = null!;

    void Establish()
    {
        _forwardedKeys = [];
        _appendResultFor = (_, key, correlationId) =>
        {
            var alreadyAppended = _forwardedKeys.Contains(key);
            _forwardedKeys.Add(key);
            return new(AppendResult.Success(correlationId, 1UL), alreadyAppended ? AppendOutcome.AlreadyAppended : AppendOutcome.Committed);
        };
    }

    async Task Because()
    {
        await Forward();
        await Forward(_replay);
        await Forward(_replay);
        await Forward(_otherReplay);
    }

    [Fact] void should_forward_the_history_again_for_a_replay() => _forwardedKeys.Distinct().Count().ShouldEqual(_events.Length * 3);
    [Fact] void should_repeat_the_keys_of_a_redelivered_replay() => _forwardedKeys.Count.ShouldEqual(_events.Length * 4);
}
