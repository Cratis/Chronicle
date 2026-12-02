// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_completes;

public class and_the_handler_is_cancelled_while_connecting : given.a_reducer_reconnecting_asynchronously
{
    bool _wasWaiting;

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _wasWaiting = !reconnect.IsCompleted;
        await _handlerCancellation.CancelAsync();
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_have_cancelled_during_the_wait() => _wasWaiting.ShouldBeTrue();
    [Fact] void should_not_register_again() => (_registrationsAfterCompletion + ReconnectedRegistrations).ShouldEqual(0);
    [Fact] void should_not_log_an_error() => HasErrorLog().ShouldBeFalse();
}
