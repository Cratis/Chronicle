// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class is_restored_on_subscription : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_only_the_work_that_was_stored(bool hasStoredRequest)
    {
        if (hasStoredRequest)
        {
            await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
            await _observer.ReplayPartition(_partition);
            _observer.SetSubscription(ObserverSubscription.Unsubscribed);
            await Complete(0);
        }

        await Reactivate();
        var startsBeforeSubscription = _starts.Count;
        await _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero);
        await _observer.RunWatchdogAsync();

        _starts.Skip(startsBeforeSubscription).Select(_ => _.Request.ToSequenceNumber)
            .ShouldEqual(hasStoredRequest ? new[] { EventSequenceNumber.Max } : []);
    }
}
