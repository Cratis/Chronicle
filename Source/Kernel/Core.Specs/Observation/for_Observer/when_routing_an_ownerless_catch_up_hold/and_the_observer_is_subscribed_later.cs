// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// Without a subscription nothing says which events the partition waits for. The hold stays until there is one, and is
/// settled then.
/// </summary>
public class and_the_observer_is_subscribed_later : given.an_observer_with_a_stored_catch_up_hold
{
    bool _heldWithoutSubscription;

    async Task Establish()
    {
        await RestoreStoredHold(_grantPosition, _partition);
        _observer.SetSubscription(ObserverSubscription.Unsubscribed);
        await RouteAndSettle();
        _heldWithoutSubscription = _stateStorage.State.CatchingUpPartitions.Contains(_partition);
        _observer.SetSubscription(subscription);
    }

    Task Because() => RouteAndSettle();

    [Fact] void should_hold_the_partition_while_unsubscribed() => _heldWithoutSubscription.ShouldBeTrue();
    [Fact] void should_start_catch_up_from_the_position_in_the_job_request() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _jobPosition));
}
