// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_the_settlement_failure_cannot_be_stored : given.a_failing_partition_during_a_catch_up_walk
{
    readonly failing_storage<FailedPartitions> _failures = new();

    public and_the_settlement_failure_cannot_be_stored() =>
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_still_owe_the_skipped_event(bool refused)
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo((EventSequenceNumber)8UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition)
            .Returns(GetSequenceNumberError.StorageError);
        var cursorBeforeConclusion = _stateStorage.State.NextEventSequenceNumber;

        // A refusal is thrown although this observer still owns the definition.
        if (refused) _failures.Error = new ObserverKeyDoesNotMatchDefinition(_observerKey, (EventSequenceId)"another-sequence");
        _failures.FailWrites = true;

        await Catch.Exception(ConcludeWalk);

        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(cursorBeforeConclusion);
        (await _observer.GetFailedPartitionKeys()).ShouldNotContain((Key)Partition);
    }
}
