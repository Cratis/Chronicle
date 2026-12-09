// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_fails;

public class and_the_stream_is_refused_until_a_new_connection : given.a_reconnecting_reducer
{
    ConnectionId _refusedId;
    int _reconnectWorkBeforeNewConnection;
    int _registrationsBeforeNewConnection;

    async Task Because()
    {
        _refusedId = _eventStore.Connection.Lifecycle.ConnectionId;
        _streams[0].OnError(new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller.")));
        _reconnectWorkBeforeNewConnection = _reconnectWork.Count;
        _registrationsBeforeNewConnection = _registrations.Count;

        Disconnect();
        await ReconnectAndDeliver();
    }

    [Fact] void should_not_schedule_its_own_reconnect() => _reconnectWorkBeforeNewConnection.ShouldEqual(0);
    [Fact] void should_not_reregister_on_the_refused_connection() => _registrationsBeforeNewConnection.ShouldEqual(1);
    [Fact] void should_report_the_session_lost_once() => _eventStore.Connection.Received(1).ReportSessionLost(_refusedId);
    [Fact] void should_register_again_with_the_new_connection_id() =>
        _registrations.Select(registration => (ConnectionId)registration.ConnectionId).ShouldEqual([_refusedId, _eventStore.Connection.Lifecycle.ConnectionId]);
    [Fact] async Task should_deliver_after_resuming() => (await _result.Task).DeliveryId.ShouldEqual(42UL);
}
