// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_partition_replay_of_a_failed_partition : an_observer_with_subscription
{
    protected const string Partition = "partition";
    protected readonly JobId _replay = JobId.New();
    protected readonly ReplayEpoch _epoch = new(Guid.NewGuid());
    protected RetryFailedPartitionRequest _retry;

    async Task Establish()
    {
        await _observer.PartitionFailed(
            Partition,
            1UL,
            ["first"],
            string.Empty,
            FailureKind.Handling,
            null,
            null,
            new PartitionFailureContext(ReplayEpoch: new ReplayEpoch(Guid.NewGuid()), ReplayUpTo: 9UL));
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        _retry = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replay)));
        await _observer.ReplayPartitionTo(Partition, 7UL);
    }

    protected Task ReportReplayFailure() => _observer.PartitionFailed(
        Partition,
        3UL,
        ["replay"],
        string.Empty,
        FailureKind.Handling,
        null,
        null,
        new PartitionFailureContext(ReplayEpoch: _epoch, ReplayUpTo: 7UL) { ReplayJobId = _replay });
}
