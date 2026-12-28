// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_the_compatibility_check_is_answered_only_when_repeated : given.a_connection_whose_compatibility_check_was_not_answered
{
    async Task Because()
    {
        await AdvanceToTheRepeat();
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_know_the_capabilities() => _connection.CapabilitiesAreKnown.ShouldBeTrue();
    [Fact] void should_not_reconnect() => _connectsPerServer[_a].ShouldEqual(1);
}
