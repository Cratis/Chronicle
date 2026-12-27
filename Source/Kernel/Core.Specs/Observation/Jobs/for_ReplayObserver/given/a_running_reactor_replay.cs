// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Jobs.Stages;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

/// <summary>
/// A started replay, of a reactor unless a specification says otherwise, whose steps remain running until the specifications report their outcomes.
/// Retries are due at once. Step identities are captured during preparation, including fresh partitions.
/// </summary>
public class a_running_reactor_replay : a_replay_observer_job
{
    readonly Dictionary<Guid, IHandleEventsForPartition> _stepsById = [];
    readonly List<Guid> _stepIds = [];
    protected IJobsManager _jobsManager;

    protected virtual int NumberOfPartitions => 1;

    protected virtual ObserverType ObserverTypeToReplay => ObserverType.Reactor;

    protected virtual IEnumerable<JobState> OtherJobsForObserver => [];

    protected virtual ulong? OwnershipEpoch => null;

    protected virtual ulong? ClaimEpochAfterFirstRead => null;

    protected virtual bool StartIsExpectedToSucceed => true;

    protected virtual ulong? ClaimEpochAtStart => OwnershipEpoch;

    protected static ObserverState StateWithReplayClaim(ulong epoch) =>
        ObserverState.Empty with { ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, null, new(epoch), EventSequenceNumber.First, []) };

    protected int RetriesOf(int index) => CallsTo(_stepIds[index], nameof(IJobStep.Retry));

    protected int Started => _stepIds.Count(id => CallsTo(id, nameof(IJobStep.Start)) > 0);

    protected Task FailByTimeout(int index) => _job.OnStepFailed(
        _stepIds[index],
        JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            new HandleEventsForPartitionResult(EventSequenceNumber.Unavailable)
            {
                TransientFailure = new(new("partition", Properties.ArrayIndexers.NoIndexers), 42ul, ["Response did not arrive on time"])
            },
            ["Response did not arrive on time"],
            string.Empty)));

    protected Task Succeed(int index) => _job.OnStepSucceeded(
        _stepIds[index],
        JobStepResult.Succeeded(new HandleEventsForPartitionResult(EventSequenceNumber.Unavailable)));

    protected async Task<bool> ResumeWithObserverNotEnteringReplay()
    {
        _observer.IsSubscribed().Returns(true);
        _observer.GetState().Returns(ObserverState.Empty with { RunningState = ObserverRunningState.Active });
        _observer.Replay().Returns(JobId.New());
        return (await _job.Resume()).IsSuccess;
    }

    protected async Task<bool> ResumeWithObserverReplaying()
    {
        _observer.IsSubscribed().Returns(true);
        _observer.GetState().Returns(ObserverState.Empty with { RunningState = ObserverRunningState.Replaying });
        return (await _job.Resume()).IsSuccess;
    }

    protected override void ConfigureSilo()
    {
        _silo.AddService(Options.Create(new JobsOptions { MaxStepAttempts = 3, StepRetryBackoff = TimeSpan.Zero }));
        var jobsStorage = Substitute.For<Cratis.Choreography.Storage.IJobsStorage>();
        jobsStorage.GetFor(Arg.Any<string>(), Arg.Any<string>()).Returns(new Cratis.Choreography.Storage.JobsStorage(_jobStorage, _jobStepStorage));
        _silo.AddService(jobsStorage);
    }

    async Task Establish()
    {
        _observer.GetFailedPartitionKeys().Returns([]);
        _jobsManager = Substitute.For<IJobsManager>();
        _jobsManager.GetAllJobs().Returns(_ => Task.FromResult<IImmutableList<JobState>>(OtherJobsForObserver.ToImmutableList()));
        _silo.AddProbe(_ => _jobsManager);
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>())
            .Returns(_ => CreateKeys([.. Enumerable.Range(0, NumberOfPartitions).Select(index => new Key($"partition-{index}", Properties.ArrayIndexers.NoIndexers))]));
        _silo.AddProbe<IHandleEventsForPartition>(identity => StepFor(Guid.Parse(identity.ToString().Split('+')[0])));

        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>())
            .Returns(_ => Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(
                _stepIds.Select(id => new JobStepState
                {
                    Id = new(_jobId, id),
                    Type = typeof(IHandleEventsForPartition),
                    Status = CallsTo(id, nameof(IJobStep.Start)) > 0 ? JobStepStatus.Running : JobStepStatus.Unknown
                }).ToImmutableList())));

        if (ClaimEpochAtStart is ulong epoch)
        {
            if (ClaimEpochAfterFirstRead is ulong later)
            {
                _observer.GetState().Returns(StateWithReplayClaim(epoch), StateWithReplayClaim(later));
            }
            else
            {
                _observer.GetState().Returns(StateWithReplayClaim(epoch));
            }
        }

        _job.PrepareSynchronouslyForTesting = true;
        var started = await _job.Start(_request with { ObserverType = ObserverTypeToReplay, EventTypes = [new("d9a13e10-21a4-4cfc-896e-fda8dfeb79bb", EventTypeGeneration.First)], OwnershipEpoch = OwnershipEpoch });
        started.IsSuccess.ShouldEqual(StartIsExpectedToSucceed);
    }

    IHandleEventsForPartition StepFor(Guid id)
    {
        if (_stepsById.TryGetValue(id, out var existing))
        {
            return existing;
        }

        var step = Substitute.For<IHandleEventsForPartition>();
        step.Prepare(Arg.Any<object>(), Arg.Any<JobStepStage>()).Returns(Task.FromResult(Result<PrepareJobStepError>.Success()));
        step.Start(Arg.Any<GrainId>()).Returns(Task.FromResult<Result<StartJobStepError>>(StartJobStepError.AlreadyStarted));
        step.Retry(Arg.Any<GrainId>(), Arg.Any<int>()).Returns(Task.FromResult(Result<StartJobStepError>.Success()));
        _stepsById[id] = step;
        _stepIds.Add(id);
        return step;
    }

    int CallsTo(Guid id, string method) => _stepsById[id].ReceivedCalls().Count(call => call.GetMethodInfo().Name == method);
}
