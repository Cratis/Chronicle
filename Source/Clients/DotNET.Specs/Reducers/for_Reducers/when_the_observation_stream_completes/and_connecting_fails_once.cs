// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_completes;

public class and_connecting_fails_once : given.a_reducer_reconnecting_asynchronously
{
    readonly InvalidOperationException _failure = new();
    int _attempts;

    protected override ValueTask<IServices> GetServices(CancellationToken cancellationToken) => ++_attempts == 1
        ? base.GetServices(cancellationToken)
        : ValueTask.FromResult(_reconnectedServices);

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _connectionEstablished.SetException(_failure);
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_log_the_connect_failure() => LoggedConnectFailure(_failure).ShouldBeTrue();
    [Fact] void should_back_off_before_retrying() => _delays.ShouldEqual([ReconnectDelay, ReconnectDelay * 2]);
    [Fact] void should_register_once_on_the_new_connection() => ReconnectedRegistrations.ShouldEqual(1);
}
