// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_completes;

public class and_the_handler_is_replaced_while_connecting : given.a_reactor_reconnecting_asynchronously
{
    protected override ValueTask<IServices> GetServices(CancellationToken cancellationToken)
    {
        // Model a connect that returns services despite racing with cancellation of the replaced handler.
        return new(_connectionEstablished.Task);
    }

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        _connectionEstablished.SetResult(_reconnectedServices);
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_have_replaced_the_handler() => ReferenceEquals(_reactors.GetHandlerById(_handler.Id), _handler).ShouldBeFalse();
    [Fact] void should_not_register_the_stale_handler() => (_registrationsAfterCompletion + ReconnectedRegistrations).ShouldEqual(0);
}
