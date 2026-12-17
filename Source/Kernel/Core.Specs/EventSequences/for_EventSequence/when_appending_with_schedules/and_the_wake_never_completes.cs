// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_the_wake_never_completes : given.an_event_sequence_with_schedules
{
    void Establish() => _scheduler.Wake().Returns(new TaskCompletionSource().Task);

    async Task Because() => _result = await AppendWithSchedules(Schedule("trial:vessel-1")).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_event() => _durableStorage.Events.Count.ShouldEqual(1);
    [Fact] void should_have_started_waking_the_scheduled_appends() => _scheduler.Received(1).Wake();
}
