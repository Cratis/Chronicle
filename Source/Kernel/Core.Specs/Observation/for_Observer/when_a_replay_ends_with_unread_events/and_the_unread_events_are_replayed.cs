// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_the_unread_events_are_replayed : given.an_observer_with_an_unfinished_replay
{
    PartitionClaim _held;
    PartitionClaim _started;

    async Task Because()
    {
        await ReportEndOfReplay();
        _held = _faultable.Persisted!.PartitionClaims!.Single(_ => _.Partition == _partlyRead);
        await RunTimers();
        _started = _faultable.Persisted!.PartitionClaims!.Single(_ => _.Partition == _partlyRead);

        // A job of an earlier claim reports that it is done.
        await _observer.PartitionReplayed(_partlyRead, _replayEnd, _replayEnd, [], _held.Epoch.Value, Cratis.Choreography.Jobs.JobId.New());
    }

    [Fact] void should_start_one_replay_for_each_partition() => _continued.Select(_ => _.Request.Key).ShouldContainOnly(_partlyRead, _neverRead);
    [Fact] void should_read_from_the_first_unread_events() => _continued.Select(_ => _.Request.FromSequenceNumber).ShouldContainOnly((EventSequenceNumber)21UL, EventSequenceNumber.First);
    [Fact] void should_read_up_to_the_end_of_the_replay() => _continued.TrueForAll(_ => _.Request.ToSequenceNumber == _replayEnd).ShouldBeTrue();
    [Fact] void should_hold_back_everything_after_the_replay() => _continued.TrueForAll(_ => _.Request.HeldBackFrom! == _afterReplay).ShouldBeTrue();
    [Fact] void should_run_under_a_newer_claim() => (_started.Epoch.Value > _held.Epoch.Value).ShouldBeTrue();
    [Fact] void should_give_the_job_the_newer_claim() => _continued.Single(_ => _.Request.Key == _partlyRead).Request.OwnershipEpoch.ShouldEqual(_started.Epoch.Value);
    [Fact] void should_ignore_the_report_of_the_earlier_claim() => _faultable.Persisted!.PartitionClaims!.Single(_ => _.Partition == _partlyRead).Epoch.ShouldEqual(_started.Epoch);
    [Fact] void should_still_hold_the_partition() => _faultable.Persisted!.ReplayingPartitions.ShouldContain(_partlyRead);
}
