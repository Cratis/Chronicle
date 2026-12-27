// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_claim_of_its_catch_up_cannot_be_saved : given.a_failing_partition_during_a_catch_up_walk
{
    readonly faultable_observer_state_storage _storage = new();
    EventSequenceNumber[] _recoveriesWhenTheCursorPassed = [];
    bool _claimWriteFailed;
    bool _cursorPassed;
    bool _heldWhenTheCursorPassed;

    public and_the_claim_of_its_catch_up_cannot_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _storage : null!;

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
        _storage.Writing = state =>
        {
            if (_cursorPassed || !state.NextEventSequenceNumber.IsActualValue || state.NextEventSequenceNumber <= 9UL) return;

            // Nothing after this write reads the skipped event again, so its owner must exist by now.
            _cursorPassed = true;
            _heldWhenTheCursorPassed = state.CatchingUpPartitions.Contains((Key)Partition);
            _recoveriesWhenTheCursorPassed = _failedPartitionsStorage.State.Partitions
                .Where(_ => _.Partition == (Key)Partition)
                .Select(_ => _.EffectiveRetryStart)
                .ToArray();
        };
    }

    Task Because() => ConcludeWalk();

    [Fact] void should_leave_the_skipped_event_to_a_recovery_before_the_cursor_passes_it() => _recoveriesWhenTheCursorPassed.ShouldContainOnly((EventSequenceNumber)8UL);
    [Fact] void should_not_keep_a_hold_for_a_catch_up_that_never_started() => _heldWhenTheCursorPassed.ShouldBeFalse();
}
