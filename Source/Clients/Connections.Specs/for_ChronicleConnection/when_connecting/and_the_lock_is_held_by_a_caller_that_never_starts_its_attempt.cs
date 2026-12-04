// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

/// <summary>
/// The connect lock is held by a caller that never got to start its attempt. The safeguard that replaces a stuck lock
/// used to look only at attempts that had started, so this one was held for as long as the process lived (#6550).
/// </summary>
public class and_the_lock_is_held_by_a_caller_that_never_starts_its_attempt : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 1;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    Exception _firstWaiter;
    bool _abandonedAfterFirstWait;
    Exception _waiterPastTheBound;
    Exception _callerAfterwards;

    async Task Because()
    {
        _streams[_a] = Healthy;

        // Stands for a caller that was handed the lock and whose continuation is never scheduled.
        var connectLock = (SemaphoreSlim)typeof(ChronicleConnection).GetField("_connectLock", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_connection)!;
        await connectLock.WaitAsync();

        _firstWaiter = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
        _abandonedAfterFirstWait = _logger.Messages.Any(_ => _.Contains("is abandoned"));

        _time.Advance(TimeSpan.FromSeconds((ConnectTimeout * 2) + 1));
        _waiterPastTheBound = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
        _callerAfterwards = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    [Fact] void should_time_out_the_first_waiter() => _firstWaiter.ShouldBeOfExactType<ConnectionTimedOut>();
    [Fact] void should_not_abandon_the_lock_within_the_bound() => _abandonedAfterFirstWait.ShouldBeFalse();
    [Fact] void should_time_out_the_waiter_past_the_bound() => _waiterPastTheBound.ShouldBeOfExactType<ConnectionTimedOut>();
    [Fact] void should_log_that_the_attempt_is_abandoned() => _logger.Messages.ShouldContain(_ => _.Contains("is abandoned"));
    [Fact] void should_let_the_next_caller_connect() => _callerAfterwards.ShouldBeNull();
    [Fact] void should_be_connected_afterwards() => _isConnected.ShouldBeTrue();
}
