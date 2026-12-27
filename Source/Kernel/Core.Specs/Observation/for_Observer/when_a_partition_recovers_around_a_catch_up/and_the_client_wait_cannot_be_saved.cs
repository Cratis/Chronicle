// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_client_wait_cannot_be_saved : given.a_failing_partition_during_a_catch_up_walk
{
    readonly failing_storage<FailedPartitions> _failures = new();
    EventSequenceNumber _cursorBeforeConclusion;

    public and_the_client_wait_cannot_be_saved() =>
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
        _failures.FailWrites = true;
    }

    async Task Because()
    {
        try
        {
            await ConcludeWalk();
        }
        catch (IOException)
        {
            // Only the durable progress matters: a watchdog must still be able to retry the old range.
        }
    }

    [Fact] void should_keep_the_cursor_before_the_unstored_skip() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_cursorBeforeConclusion);
}
