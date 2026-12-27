// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_run_changes_while_the_failure_is_cleared : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    readonly for_Observer.given.controlled_observer_state_storage _writes = new();

    public and_the_run_changes_while_the_failure_is_cleared() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _writes : null!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_catch_up_from_the_next_position_after_recovery(bool replacesSubscription)
    {
        ObserverHasMovedTo(44);
        var rewind = Task.CompletedTask;
        await Retry(beforeReading: () => _writes.BeforeWrite = () =>
        {
            if (IsFailed(partition)) return Task.CompletedTask;
            _writes.BeforeWrite = () => Task.CompletedTask;
            _events.Append(44, partition.Value.ToString()!);
            if (replacesSubscription)
            {
                _observer.SetSubscription(subscription with { InstallationId = SubscriptionInstallationId.New() });
            }
            else
            {
                // A discard while disconnected rewinds before trying to write. Let that write wait for the recovery's write.
                var running = _writes.State.RunningState;
                _writes.State = _writes.State with { RunningState = ObserverRunningState.Disconnected };
                rewind = _observer.LiveDeliveriesDiscarded([new(other_partition, _undelivered, _undelivered)]);
                _writes.State = _writes.State with { RunningState = running };
            }

            return Task.CompletedTask;
        });
        await rewind;

        StartedRequests<CatchUpObserverPartitionRequest>().ShouldContain(_ => _.Key == partition && _.FromSequenceNumber == _undelivered);
    }
}
