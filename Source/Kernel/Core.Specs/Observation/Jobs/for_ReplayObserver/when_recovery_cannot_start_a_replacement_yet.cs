// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_recovery_cannot_start_a_replacement_yet : given.a_recovering_replay_with_a_step_plan
{
    void Establish() => _eventStoreStorage.GenerationInitialization.GetReceipts().Returns(Task.FromResult<IReadOnlyList<GenerationInitializationReceipt>>(
    [
        new(new("orders"), GenerationInitializationStep.FloorVerified, "store", "evidence", new(Guid.NewGuid()), 1, DateTimeOffset.UtcNow),
        new(new("orders"), GenerationInitializationStep.LegacyWorkReconciled, "store", "evidence", new(Guid.NewGuid()), 1, DateTimeOffset.UtcNow)
    ]));

    [Theory]
    [InlineData(JobStatus.StartingSteps)]
    [InlineData(JobStatus.Stopped)]
    public async Task should_hold_the_job_without_recording_a_failure(JobStatus status)
    {
        _stateStorage.State.Status = status;

        if (status == JobStatus.Stopped)
        {
            (await _job.CanResumeForTesting()).ShouldBeFalse();
        }
        else
        {
            (await Catch.Exception(_job.ResumeForTesting)).ShouldBeOfExactType<GenerationInitializationReplayNotSupported>();
        }

        _stateStorage.State.Status.ShouldEqual(status);
        _stateStorage.State.StatusChanges.ShouldBeEmpty();
        _observer.ReceivedCalls().ShouldBeEmpty();
        _replayServiceClient.ReceivedCalls().ShouldBeEmpty();
    }
}
