// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_reach_no_longer_applies : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish() => AllowReplay();

    [Theory]
    [InlineData("failure")]
    [InlineData("partition replay")]
    [InlineData("observer replay")]
    [InlineData("subscription")]
    [InlineData("rewind")]
    public async Task should_deliver_the_event_again(string change)
    {
        _events.Append(44, partition.Value.ToString()!);
        await Retry();

        // Leaves nothing to catch up, so no job the change would start holds back the event when it is offered again.
        _events.Redact(_undelivered.Value);
        _events.Redact(44);
        switch (change)
        {
            case "failure":
                await _observer.PartitionFailed(partition, 44UL, ["failed again"], string.Empty, FailureKind.Handling);
                await _observer.ClearFailedPartitions();
                break;
            case "partition replay":
                await _observer.ReplayPartitionTo(partition, 42UL);
                await _observer.PartitionReplayed(partition, 42UL);
                break;
            case "observer replay":
                await _observer.Replay();
                await _observer.Replayed(42UL);
                break;
            case "rewind":
                ObserverHasMovedTo(45);
                var running = _stateStorage.State.RunningState;
                _stateStorage.State = _stateStorage.State with { RunningState = ObserverRunningState.Disconnected };
                await _observer.LiveDeliveriesDiscarded([new(other_partition, 43UL, 43UL)]);
                _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_undelivered);
                _stateStorage.State = _stateStorage.State with { RunningState = running };
                break;
            case "subscription":
                await Resubscribe();
                break;
        }

        ObserverHasMovedTo(43);
        await _observer.Handle(partition, [_events.At(44UL)]);
        _receivedByHealthyClient.Count(_ => _ == 44UL).ShouldEqual(2);
    }
}
