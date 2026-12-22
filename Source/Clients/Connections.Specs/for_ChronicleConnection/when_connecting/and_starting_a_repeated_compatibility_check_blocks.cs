// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_starting_a_repeated_compatibility_check_blocks : given.a_connection_whose_compatibility_check_was_not_answered
{
    ManualResetEventSlim _release;
    bool _knownAfterTheTimeout;

    void Establish() => _release = new();

    async Task Because()
    {
        var starting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var backingOff = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repeatAnswer = () =>
        {
            starting.TrySetResult();

            // Bounded, so a check that blocks its caller fails this spec instead of hanging it.
            _release.Wait(TimeSpan.FromSeconds(15));
            return Answer("blocked");
        };
        _time.Advance(TimeSpan.FromSeconds(1));
        await starting.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        _repeatAnswer = () => Answer("later");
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
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _release.Set();

    [Fact] void should_leave_the_capabilities_unknown_after_the_timeout() => _knownAfterTheTimeout.ShouldBeFalse();
    [Fact] void should_know_the_capabilities_from_the_later_answer() => _connection.Capabilities.ShouldContainOnly("later");
}
