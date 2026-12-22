// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_repeated_compatibility_check_hangs : given.a_connection_whose_compatibility_check_was_not_answered
{
    bool _knownAfterTheTimeout;

    async Task Because()
    {
        var hanging = new TaskCompletionSource<CompatibilityResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var answeredAgain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var backingOff = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repeatAnswer = () => hanging.Task;
        await AdvanceToTheRepeat();

        _repeatAnswer = () =>
        {
            answeredAgain.TrySetResult();
            return Answer("later");
        };
        _time.TimerCreated = () =>
        {
            if (_time.TimerDueTimes[^1] == TimeSpan.FromSeconds(2))
            {
                backingOff.TrySetResult();
            }
        };
        _time.Advance(TimeSpan.FromSeconds(30));
        await backingOff.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _knownAfterTheTimeout = _connection.CapabilitiesAreKnown;
        _time.Advance(TimeSpan.FromSeconds(2));
        await answeredAgain.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_leave_the_capabilities_unknown_after_the_timeout() => _knownAfterTheTimeout.ShouldBeFalse();
    [Fact] void should_know_the_capabilities_from_the_later_answer() => _connection.Capabilities.ShouldContainOnly("later");
}
