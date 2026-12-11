// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_partition_replay_reports_back_from_another_job : given.an_observer_with_metrics
{
    static readonly Key _partition = "partition";
    static readonly JobId _current = JobId.New();
    static readonly JobId _reportingJob = JobId.New();
    readonly given.RecordingObserverLogger _logs = new();

    protected override ILogger<Observer> CreateLogger() => _logs;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            LastHandledEventSequenceNumber = 41,
            NextEventSequenceNumber = 42
        };
        _jobsManager
            .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_current)));
        await _observer.ReplayPartition(_partition);
    }

    async Task Because() => await _observer.PartitionReplayed(_partition, 41UL, 41UL, [], null, _reportingJob);

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_log_that_it_ignored_the_completion() => _logs.Information.ShouldContain(_ => _.Contains(_reportingJob.ToString(), StringComparison.Ordinal));
}
