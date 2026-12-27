// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// Delivering without knowing the address could start a second activation, so the step stops and is run again.
/// </summary>
public class and_the_address_of_a_collapsing_projection_cannot_be_asked_for : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    bool _failed;

    protected override void OnDelivered() => _observer.GetSubscription().Returns<ObserverSubscription>(_ => throw new TimeoutException());

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        _failed = result.Match(stepResult => stepResult.TryGetError(out var error) && !error.Cancelled, _ => true);
    }

    [Fact] void should_not_deliver_the_next_call() => string.Join(", ", _addresses).ShouldEqual(FirstAddress);
    [Fact] void should_fail_the_step() => _failed.ShouldBeTrue();
    [Fact] void should_not_report_a_failed_partition() => _observer.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldBeFalse();
}
