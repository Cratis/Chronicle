// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_while_a_partition_is_replaying;

/// <summary>
/// The catch-up in one sweep left the source out. Its replay ends before or after the catch-up reports.
/// </summary>
[PerFactSpecificationLifecycle]
public class in_one_sweep_and_the_replay_ends : given.a_catch_up_beside_a_partition_replay
{
    async Task CatchUpAndEndTheReplay(bool replayEndsFirst)
    {
        var deliveredBySweep = new List<AppendedEvent>();
        _observer.SetSubscription(_pageSubscription);
        var job = new given.a_one_sweep_catch_up_job_run();
        await job.InitializeAsync();
        job.RegisterWith(_observer, _catchUpJob);
        var step = new given.a_page_sweep_step_run();
        await step.InitializeAsync();
        await step.Run(_observer, _pageSubscription, _events, await job.Prepare(_catchUp, _pageSubscription), deliveredBySweep);
        _receivedByHealthyClient.AddRange(deliveredBySweep.Select(_ => _.Context.SequenceNumber));

        if (replayEndsFirst) await ConcludeReplay();
        await _observer.CaughtUp(_catchUpJob, _missedOfOtherSource, _missedOfOtherSource);
        if (!replayEndsFirst) await ConcludeReplay();
        await RunAndReportStartedPartitionCatchUps();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_deliver_every_missed_event_once(bool replayEndsFirst)
    {
        await CatchUpAndEndTheReplay(replayEndsFirst);
        _receivedByHealthyClient.Select(_ => _.Value).Order().ShouldContainOnly([_missed.Value, _missedOfOtherSource.Value]);
    }
}
