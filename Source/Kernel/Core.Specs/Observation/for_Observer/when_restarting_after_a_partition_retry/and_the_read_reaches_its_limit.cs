// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_read_reaches_its_limit : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish()
    {
        for (ulong sequenceNumber = 44; sequenceNumber <= 400; sequenceNumber++)
        {
            _events.Append(sequenceNumber, partition.Value.ToString()!);
        }
        _events.Redact(_undelivered.Value);
    }

    async Task Because() => await Retry();

    [Fact] void should_not_cross_the_unread_events() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(299));
    [Fact] void should_store_the_handled_result() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(new EventSequenceNumber(400));
}
