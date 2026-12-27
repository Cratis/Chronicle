// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_client_reconnects_after_only_its_partition_was_read : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        _events.Redact(_undelivered.Value);
        _events.Append(44, partition.Value.ToString()!);
        await Retry();
    }

    async Task Because()
    {
        _jobsManager.ClearReceivedCalls();
        await Resubscribe();
        await RunStartedCatchUps();
    }

    [Fact] void should_not_repeat_the_retried_event() => _receivedByHealthyClient.Count(_ => _ == 44UL).ShouldEqual(1);
}
