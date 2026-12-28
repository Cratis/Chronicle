// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_a_reactor_does_not_stop : given.a_client_delivering_to_a_reactor
{
    bool _handlerExited;

    async Task Because()
    {
        await StartDelivery();
        await Task.Run(_client.Dispose).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _handlerExited = _exited.Task.IsCompleted;
        ReleaseHandler();
        await _exited.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    [Fact] void should_dispose_the_connection_without_waiting_indefinitely_for_the_handler()
    {
        _handlerExited.ShouldBeFalse();
        _connection.Received(1).Dispose();
    }
}
