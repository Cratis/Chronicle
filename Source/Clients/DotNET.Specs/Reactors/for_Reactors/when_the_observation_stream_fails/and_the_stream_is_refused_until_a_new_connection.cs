// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_fails;

public class and_the_stream_is_refused_until_a_new_connection : given.a_reactor_whose_stream_completes
{
    readonly ConnectionId _newId = ConnectionId.New();
    ConnectionId _refusedId;
    int _registrationsBeforeNewConnection;

    async Task Because()
    {
        await _reactors.Register();
        _refusedId = _connectionLifecycle.ConnectionId;
        FailTheFirstStream(new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller.")));
        _registrationsBeforeNewConnection = _registrationIds.Count;

        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        _connectionLifecycle.ConnectionId.Returns(_newId);
        await _reactors.Register();
    }

    [Fact] void should_not_schedule_its_own_reconnect() => _reconnectWork.ShouldBeEmpty();
    [Fact] void should_not_reregister_on_the_refused_connection() => _registrationsBeforeNewConnection.ShouldEqual(1);
    [Fact] void should_report_the_session_lost_once() => _eventStore.Connection.Received(1).ReportSessionLost(_refusedId);
    [Fact] void should_register_again_with_the_new_connection_id() => _registrationIds.ShouldEqual([_refusedId, _newId]);

    void Destroy()
    {
        _reactors.Release();
        _firstStream.Dispose();
    }
}
