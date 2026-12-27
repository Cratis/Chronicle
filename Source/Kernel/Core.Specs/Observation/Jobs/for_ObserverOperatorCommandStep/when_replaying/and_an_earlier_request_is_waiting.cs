// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ObserverOperatorCommandStep.when_replaying;

public class and_an_earlier_request_is_waiting : given.an_observer_to_give_commands_to
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    async Task should_follow_the_job_or_end_the_wait(bool starts, bool removed)
    {
        var job = JobId.New();
        var definition = new ObserverDefinition { Identifier = "waiting-projection", Type = ObserverType.Projection };
        var waiting = new ObserverState
        {
            IsReplaying = true,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, JobId.NotSet, new ClaimEpoch(1UL), EventSequenceNumber.First, [])
        };
        var after = starts
            ? waiting with { ObserverWideClaim = waiting.ObserverWideClaim! with { Job = job } }
            : waiting with { IsReplaying = false, ObserverWideClaim = null };
        var waitingSnapshot = new ObserverInformationSnapshot(definition, waiting, true, null);
        var afterSnapshot = new ObserverInformationSnapshot(removed ? ObserverDefinition.Empty : definition, after, !removed, null);
        _observer.Replay().Returns(JobId.NotSet);
        _observer.GetInformation().Returns(waitingSnapshot, waitingSnapshot, waitingSnapshot, afterSnapshot);

        var followed = await ObserverOperatorCommandStep.Give(_observer, ObserverOperatorCommand.Replay, 1, TimeSpan.Zero, CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5));

        ObserverInformationConverters.ToObserverInformation(definition, waiting).IsReplayWaiting.ShouldBeTrue();
        followed.ShouldEqual(starts ? job : JobId.NotSet);
        await _observer.Received(1).Replay();
        await _observer.Received(4).GetInformation();
    }
}
