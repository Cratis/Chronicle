// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_while_a_partition_is_replaying;

/// <summary>
/// The replay ends, and its own catch-up has read event 10, before event 12 of that source is stored. The catch-up over all
/// event sources left the source out. Its steps end at event 11, the last event when they were prepared, so events 12 and 13 are
/// left to the handoff to live delivery that follows it.
/// </summary>
public class with_a_step_per_event_source_and_the_replay_ends_first : given.a_catch_up_beside_a_partition_replay
{
    static readonly EventSequenceNumber _storedAfterItsCatchUp = 12UL;
    static readonly EventSequenceNumber _storedForOtherSource = 13UL;

    async Task Because()
    {
        var job = new given.a_catch_up_job_run();
        await job.InitializeAsync();
        var steps = await job.Prepare(_observer, _catchUpJob, _catchUp, _events);

        await ConcludeReplay();
        await RunAndReportStartedPartitionCatchUps();
        _events.Append(_storedAfterItsCatchUp.Value, partition.Value.ToString()!);
        _events.Append(_storedForOtherSource.Value, other_partition.Value.ToString()!);

        var progress = new JobStateWithLastHandledEvent();
        foreach (var step in steps)
        {
            progress.HandleResult(await RunPartitionStep(step), new JsonSerializerOptions());
        }

        await _observer.CaughtUp(_catchUpJob, progress.LastHandledEventSequenceNumber, progress.LastScannedEventSequenceNumber);

        // The handoff runs in a timer of its own, and leaves what it can not deliver to another catch-up.
        await _silo.TimerRegistry.FireAllAsync();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_the_missed_event_once() => _receivedByHealthyClient.Count(_ => _ == _missed).ShouldEqual(1);
    [Fact] void should_deliver_the_event_stored_after_the_catch_up_of_the_replay_once() => _receivedByHealthyClient.Count(_ => _ == _storedAfterItsCatchUp).ShouldEqual(1);
    [Fact] void should_deliver_the_later_event_of_the_other_source_once() => _receivedByHealthyClient.Count(_ => _ == _storedForOtherSource).ShouldEqual(1);
    [Fact] void should_not_have_failed_any_partition() => (IsFailed(partition) || IsFailed(other_partition)).ShouldBeFalse();
}
