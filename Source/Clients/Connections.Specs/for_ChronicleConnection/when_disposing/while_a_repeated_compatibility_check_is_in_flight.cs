// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_disposing;

public class while_a_repeated_compatibility_check_is_in_flight : given.a_connection_whose_compatibility_check_was_not_answered
{
    async Task Because()
    {
        var hanging = new TaskCompletionSource<CompatibilityResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _repeatAnswer = () => hanging.Task;
        await AdvanceToTheRepeat();
        _connection.Dispose();
        await _connection.CompatibilityCheckRepeat.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_not_ask_again() => _checks.ShouldEqual(2);
}
