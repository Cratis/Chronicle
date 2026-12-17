// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.States.for_Routing.when_entering;

/// <summary>
/// With a failed partition, the check for catch-up work must look for the subscription's event types, not a stale definition's.
/// </summary>
public class and_a_healthy_partition_has_a_subscription_only_event_type : given.a_routing_state_with_a_failed_partition
{
    static readonly EventType _subscribed = new("e433be87-2d05-49b1-b093-f0cec977429b", EventTypeGeneration.First);

    void Establish()
    {
        _subscription = _subscription with { EventTypes = [_subscribed] };
        _partitionsWithEventsBehind = [_failedPartition, _healthyPartition];
    }

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_look_the_keys_up_with_the_subscription_types() => _storage.GetEventStore(Arg.Any<Concepts.EventStoreName>()).GetNamespace(Arg.Any<Concepts.EventStoreNamespaceName>()).ObserverKeyIndexes
        .Received().GetFor(Arg.Any<ObserverKey>(), Arg.Is<ObserverReaderScope>(_ => !_.IsWildcard && _.EventTypes.SequenceEqual(new[] { _subscribed })));
}
