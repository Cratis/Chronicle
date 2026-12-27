// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// Not knowing about a newer address is no reason to stop, let alone to fail the partition, so the step goes on as it was.
/// </summary>
public class and_the_address_of_a_collapsing_projection_cannot_be_asked_for : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    bool _succeeded;

    protected override void OnDelivered()
    {
        // Setting it up a second time would call it, and then the subscriber is the one that fails.
        if (_addresses.Count == 1)
        {
            _observer.GetSubscription().Returns<ObserverSubscription>(_ => throw new TimeoutException());
        }
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        _succeeded = result.Match(stepResult => !stepResult.TryGetError(out var _), _ => false);
    }

    [Fact] void should_deliver_the_next_call_to_the_same_address() => string.Join(", ", _addresses).ShouldEqual($"{FirstAddress}, {FirstAddress}");
    [Fact] void should_succeed() => _succeeded.ShouldBeTrue();
    [Fact] void should_not_report_a_failed_partition() => _observer.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldBeFalse();
}
