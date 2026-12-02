// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_completes;

public class and_the_handler_is_replaced_while_connecting : given.a_reducer_reconnecting_asynchronously
{
    readonly IReducerHandler _replacement = Substitute.For<IReducerHandler>();

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _handlersByModelType[typeof(ReadModel)] = _replacement;
        _connectionEstablished.SetResult(_reconnectedServices);
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_have_replaced_the_handler() => ReferenceEquals(_reducers.GetHandlerForReadModelType(typeof(ReadModel)), _replacement).ShouldBeTrue();
    [Fact] void should_not_register_the_stale_handler() => (_registrationsAfterCompletion + ReconnectedRegistrations).ShouldEqual(0);
}
