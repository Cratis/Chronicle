// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class ends_without_covering_the_request : a_partition_with_replay_requests
{
    [Fact]
    public async Task should_not_restart_a_refused_replay_on_its_own()
    {
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        var refused = _starts[1].Request;
        await _observer.ReleaseRefusedPartitionReplay(_partition, refused.HeldBackFrom, refused.OwnershipEpoch);
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();

        _starts.Count.ShouldEqual(2);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        _stateStorage.State.PartitionRepairs.ShouldBeNull();
    }

    [Fact]
    public async Task should_not_restart_an_unproved_completion_until_requested_again()
    {
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        await Complete(1, handledAll: false);
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();

        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        _starts.Count.ShouldEqual(2);

        await _observer.ReplayPartition(_partition);
        _starts.Count.ShouldEqual(3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_cover_a_deferral_recorded_by_this_replay(bool deferralFromReplay)
    {
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.RetryBackoff, now, now.AddHours(1), _heldBack);
        var replayEpoch = new ReplayEpoch(_starts[1].Id.Value);
        await _observer.PartitionDeferred(_partition, deferral, null, null, deferralFromReplay ? replayEpoch : null);
        if (!deferralFromReplay)
        {
            await _observer.PartitionDeferred(_partition, deferral with { Id = Guid.NewGuid() }, null, null, replayEpoch);
        }

        await Complete(1, handledAll: false);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        (_stateStorage.State.PartitionRepairs is null).ShouldEqual(deferralFromReplay);
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
        _starts.Count.ShouldEqual(2);

        var failure = _failedPartitionsStorage.State.Partitions.Single();
        await _observer.FailedPartitionRecovered(_partition, _heldBack, EventSequenceNumber.Unavailable, failure.Id, deferral.Id);
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();

        _starts.Count.ShouldEqual(deferralFromReplay ? 2 : 3);
    }

    [Fact]
    public async Task should_wait_for_the_next_watchdog_tick_when_a_repair_after_deferral_is_not_started()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(EventSequenceNumber.Unavailable);
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.RetryBackoff, now, now.AddHours(1), _heldBack);
        await _observer.PartitionDeferred(_partition, deferral, null, null, null);
        await Complete(1, handledAll: false);
        var failure = _failedPartitionsStorage.State.Partitions.Single();
        await _observer.FailedPartitionRecovered(_partition, _heldBack, EventSequenceNumber.Unavailable, failure.Id, deferral.Id);

        _startError = (_, _) => StartJobError.NotAdmitted;
        await _observer.RunWatchdogAsync();
        await ReturnToRouting();

        _starts.Count.ShouldEqual(3);
    }
}
