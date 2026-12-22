// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

[PerFactSpecificationLifecycle]
public class when_resuming_starting_steps : given.a_partition_replay_job
{
    [Theory]
    [InlineData(false, JobStepStatus.Unknown, false)]
    [InlineData(false, JobStepStatus.Unknown, true)]
    [InlineData(false, JobStepStatus.Running, false)]
    [InlineData(true, JobStepStatus.Unknown, false)]
    public async Task should_only_dispatch_after_the_required_ledger_clear(bool cleared, JobStepStatus stepStatus, bool clearFails)
    {
        var details = (await _job.PrepareStepsForTesting(_request)).Single();
        _stateStorage.State.Request = _request;
        _stateStorage.State.Status = JobStatus.StartingSteps;
        _stateStorage.State.ReplayPartitionLedgerCleared = cleared;
        _stateStorage.State.StepPlan = [new(details.Id, details.Type, details.Stage, details.Request.GetType().AssemblyQualifiedName!, JsonSerializer.Serialize(details.Request))];
        var stepState = new JobStepState
        {
            Id = new(details.Key.JobId, details.Id),
            Type = details.Type,
            Stage = details.Stage,
            IsPrepared = true,
            Status = stepStatus
        };
        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>())
            .Returns(Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create(stepState))));

        var actions = new List<string>();
        _replayStateServiceClient.BeginReplayPartitionFor(_stateStorage.State.ObserverDetails, _request.Key).Returns(_ =>
        {
            actions.Add("clear");
            return clearFails ? Task.FromException(new InvalidOperationException("injected")) : Task.CompletedTask;
        });
        var step = Substitute.For<IHandleEventsForPartition>();
        _silo.AddProbe<IHandleEventsForPartition>(_ => step);
        step.Start(Arg.Any<GrainId>()).Returns(_ =>
        {
            actions.Add("dispatch");
            return Task.FromResult(Result<StartJobStepError>.Success());
        });

        var result = await _job.Resume();

        result.IsSuccess.ShouldEqual(!clearFails);
        string[] expected = (clearFails, cleared, stepStatus) switch
        {
            (true, _, _) => ["clear"],
            (false, false, JobStepStatus.Unknown) => ["clear", "dispatch"],
            _ => ["dispatch"]
        };
        actions.SequenceEqual(expected).ShouldBeTrue();
    }
}
