// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_disposing;

public class while_the_compatibility_check_is_being_repeated : given.a_connection_whose_compatibility_check_was_not_answered
{
    async Task Because()
    {
        _connection.Dispose();
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _time.Advance(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_not_ask_again() => _checks.ShouldEqual(1);
}
