// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// Disconnecting ends the paused delivery, which releases its fence; the step then fails the partition as disconnected,
/// as it does for any client, so it is recovered when the client is back.
/// </summary>
public class and_the_client_disconnects_while_paused : given.a_job_step_delivering_to_a_debugged_client
{
    DeliveryFence _fence;

    void Establish()
    {
        _fence = FencePausedLiveDelivery();
        _client.Drain().Returns(Task.CompletedTask);
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(ObserverSubscriberResult.Disconnected());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_release_the_fence() => _ = _observer.Received(1).ReleaseDeliveryFence(_fence.Partition, _fence.ReleaseBy);

    [Fact]
    void should_report_the_partition_as_disconnected() =>
        _observer.Received(1).PartitionFailed(
            PausedPartition,
            first_event_sequence_number,
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            FailureKind.Disconnected);
}
