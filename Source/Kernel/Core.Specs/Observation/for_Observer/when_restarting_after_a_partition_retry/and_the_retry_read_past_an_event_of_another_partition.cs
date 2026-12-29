// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_retry_read_past_an_event_of_another_partition : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish() => _events.Append(44, partition.Value.ToString()!);

    async Task Because() => await RetryAndRestart();

    [Fact] void should_handle_the_failed_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(42));
    [Fact] void should_handle_the_later_event_of_the_failed_partition() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
    [Fact] void should_handle_the_event_of_the_other_partition() => _receivedByHealthyClient.ShouldContain(_undelivered);
}
