// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_subscription_or_replay_changes_during_the_read : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish() => AllowReplay();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_new_run_cursor(bool replay)
    {
        _events.Redact(_undelivered.Value);
        _events.Append(44, partition.Value.ToString()!);
        EventSequenceNumber current = _undelivered;
        ReadEventRanges(async () =>
        {
            ReadEventRanges();
            if (replay)
            {
                await _observer.Replay();
            }
            else
            {
                await Resubscribe();
            }
            current = _stateStorage.State.NextEventSequenceNumber;
        });

        await _observer.PartitionCaughtUp(partition, 44UL);

        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(current);
    }
}
