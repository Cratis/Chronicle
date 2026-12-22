// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_repeated_compatibility_check_finds_the_server_incompatible : given.a_connection_whose_compatibility_check_was_not_answered
{
    bool _knownAfterTheAnswer;

    protected override bool WatchdogTicksQuickly => true;

    async Task Because()
    {
        _repeatAnswer = () => Task.FromResult(new CompatibilityResponse { IsCompatible = false });
        await AdvanceToTheRepeat();
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _knownAfterTheAnswer = _connection.CapabilitiesAreKnown;
        _compatibility.Clear();
        await AdvanceWatchdogThroughFirstReconnectAttempt();
    }

    [Fact] void should_leave_the_capabilities_unknown() => _knownAfterTheAnswer.ShouldBeFalse();
    [Fact] void should_end_the_session() => _disconnectedCalls.ShouldEqual(1);
    [Fact] void should_connect_again() => _connectsPerServer[_a].ShouldEqual(2);
}
