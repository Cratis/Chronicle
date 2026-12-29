// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_client_wait_is_refused_by_storage : given.a_failing_partition_during_a_catch_up_walk
{
    readonly failing_storage<FailedPartitions> _failures = new();
    EventSequenceNumber _cursorBeforeConclusion;
    EventSequenceNumber _cursorAfterConclusion;
    IEnumerable<Key> _leftOutOfTheNextWalk;

    public and_the_client_wait_is_refused_by_storage() =>
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = new ConnectedClient { ConnectionId = "connection", Version = "1.0.0" } });
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _observer.SetSubscription(subscription);
        _cursorBeforeConclusion = _stateStorage.State.NextEventSequenceNumber;

        // The write is refused although this observer still owns the definition.
        _failures.Error = new ObserverKeyDoesNotMatchDefinition(_observerKey, (EventSequenceId)"another-sequence");
        _failures.FailWrites = true;
    }

    async Task Because()
    {
        await Catch.Exception(ConcludeWalk);
        _cursorAfterConclusion = _stateStorage.State.NextEventSequenceNumber;
        _leftOutOfTheNextWalk = await _observer.GetFailedPartitionKeys();
    }

    [Fact] void should_keep_the_cursor_before_the_unstored_skip() => _cursorAfterConclusion.ShouldEqual(_cursorBeforeConclusion);
    [Fact] void should_not_leave_the_partition_to_a_recovery_that_was_not_stored() => _leftOutOfTheNextWalk.ShouldNotContain((Key)Partition);
}
