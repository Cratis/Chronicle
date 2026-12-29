// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_proving_read_fails : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish()
    {
        _events.Append(44, partition.Value.ToString()!);
        ReadEventRanges(() => Task.FromException(new IOException("The event sequence could not be read.")));
    }

    async Task Because() => await Retry();

    [Fact] void should_keep_next_at_the_undelivered_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_undelivered);
    [Fact] void should_store_the_handled_result() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(new EventSequenceNumber(44));
    [Fact] void should_store_the_recovery() => IsFailed(partition).ShouldBeFalse();
}
