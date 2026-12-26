// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class survives_reactivation : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_once_after_the_existing_hold_releases(bool heldByCatchUp)
    {
        ulong? catchUpEpoch = null;
        if (heldByCatchUp)
        {
            var epochs = await _observer.GrantPartitionsBeforeStart([_partition], ClaimHolderKind.PartitionCatchUp, _heldBack);
            catchUpEpoch = epochs[_partition];
            HasOutstandingJobs(new JobState
            {
                Status = JobStatus.Running,
                Type = typeof(CatchUpObserverPartition),
                Request = new CatchUpObserverPartitionRequest(_observerKey, _definitionStorage.State.Type, _partition, _heldBack, [event_type])
                {
                    OwnershipEpoch = catchUpEpoch
                }
            });
        }
        else
        {
            await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
            HasOutstandingJobs(new JobState { Id = _starts[0].Id, Status = JobStatus.Running, Type = typeof(ReplayObserverPartition), Request = _starts[0].Request });
        }

        await _observer.ReplayPartition(_partition);
        await Reactivate();
        await ReturnToRouting();
        var beforeRelease = _starts.Count;

        beforeRelease.ShouldEqual(heldByCatchUp ? 0 : 1);
        if (heldByCatchUp) await _observer.PartitionCaughtUp(_partition, _heldBack, _heldBack, catchUpEpoch);
        else await Complete(0);
        await Complete(beforeRelease);
        await _observer.RunWatchdogAsync();

        _starts.Skip(beforeRelease).Select(_ => _.Request.ToSequenceNumber).ShouldEqual(new[] { EventSequenceNumber.Max });
        _stateStorage.State.PartitionRepairs.ShouldBeNull();
    }
}
