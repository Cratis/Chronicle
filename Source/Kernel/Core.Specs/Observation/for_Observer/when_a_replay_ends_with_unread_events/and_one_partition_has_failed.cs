// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_one_partition_has_failed : given.an_observer_with_an_unfinished_replay
{
    static readonly Key _failed = "failed";
    StoredHandOver _first;

    void Establish()
    {
        _storedJobs[_replayJob].IncompletePartitions!.Add(new(_failed, 9UL, 0UL));
        _failedPartitionsState.RegisterAttempt(_failed, 10UL, ["boom"], string.Empty);
    }

    async Task Because()
    {
        _writes.Clear();
        await ReportEndOfReplay();
        _first = _writes.First(_ => _.Next == _afterReplay);
    }

    [Fact] void should_not_have_moved_the_cursor_anywhere_else() => _writes.TakeWhile(_ => _ != _first).All(_ => _.Next < _afterReplay || _.Next == EventSequenceNumber.Unavailable).ShouldBeTrue();
    [Fact] void should_hold_only_the_partitions_without_a_failure() => _first.Replaying.Order(Comparer<Key>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()))).ShouldEqual([_neverRead, _partlyRead]);
    [Fact] void should_continue_the_partly_read_partition_after_its_last_handled_event() => ResumeOf(_partlyRead).ShouldEqual((EventSequenceNumber)21UL);
    [Fact] void should_continue_the_unread_partition_from_its_start() => ResumeOf(_neverRead).ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_claim_them_for_the_replay_that_left_them() => _first.Claims.All(_ => _.Job == _replayJob && _.Holder == ClaimHolderKind.PartitionReplay).ShouldBeTrue();
    [Fact] void should_not_claim_the_failed_partition() => _first.Claims.Any(_ => _.Partition == _failed).ShouldBeFalse();

    EventSequenceNumber ResumeOf(Key partition) => _first.Claims.Single(_ => _.Partition == partition).ResumePosition;
}
