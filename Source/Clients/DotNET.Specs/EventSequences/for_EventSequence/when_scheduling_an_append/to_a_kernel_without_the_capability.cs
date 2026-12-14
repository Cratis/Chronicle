// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_scheduling_an_append;

public class to_a_kernel_without_the_capability : given.a_scheduled_append
{
    Exception _error;

    void Establish() => _capabilityAdvertised = false;

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.ScheduleAppend("trial:vessel-1", DateTimeOffset.UtcNow, "vessel-1", "event"));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<ScheduledAppendsNotSupported>();
    [Fact] void should_send_nothing() => _request.ShouldBeNull();
    [Fact] void should_not_advertise_support() => _eventSequence.SupportsScheduledAppends.ShouldBeFalse();
}
