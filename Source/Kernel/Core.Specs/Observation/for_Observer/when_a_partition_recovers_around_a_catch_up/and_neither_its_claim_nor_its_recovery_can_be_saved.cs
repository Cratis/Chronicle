// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_neither_its_claim_nor_its_recovery_can_be_saved : given.a_failing_partition_during_a_catch_up_walk
{
    readonly faultable_observer_state_storage _storage = new();
    readonly failing_storage<FailedPartitions> _failures = new();
    EventSequenceNumber _cursorBeforeConclusion;
    bool _claimWriteFailed;

    public and_neither_its_claim_nor_its_recovery_can_be_saved() =>
        _silo.Options.StorageFactory = type =>
        {
            if (type == typeof(ObserverState)) return _storage;
            return type == typeof(FailedPartitions) ? _failures : null!;
        };

    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo((EventSequenceNumber)8UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition)
            .Returns(_ =>
            {
                // The write that follows this lookup is the one that saves the claim of the partition's catch-up.
                if (!_claimWriteFailed) _storage.FailNextWrite(new IOException("The claim could not be saved"));
                _claimWriteFailed = true;
                return Result<EventSequenceNumber, GetSequenceNumberError>.Success(9UL);
            });
        _cursorBeforeConclusion = _stateStorage.State.NextEventSequenceNumber;
        _failures.FailWrites = true;
    }

    async Task Because() =>
        // Whether the conclusion fails is an implementation choice; what it leaves behind is not.
        await Cratis.Specifications.Catch.Exception(ConcludeWalk);

    [Fact] void should_keep_the_cursor_before_the_skipped_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_cursorBeforeConclusion);
    [Fact] void should_not_keep_a_hold_that_looks_like_an_owner() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain((Key)Partition);
    [Fact] void should_not_keep_a_claim_that_looks_like_an_owner() => (_stateStorage.State.PartitionClaims ?? []).Any(_ => _.Partition == (Key)Partition).ShouldBeFalse();
}
