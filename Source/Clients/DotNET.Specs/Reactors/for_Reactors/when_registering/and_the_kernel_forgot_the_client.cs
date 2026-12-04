// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_the_kernel_forgot_the_client : given.a_reactor_whose_stream_completes
{
    async Task Because()
    {
        await _reactors.Register();
        _connectionLifecycle.ConnectionId.Returns(ConnectionId.New());
        FailTheFirstStream(new RpcException(new Status(StatusCode.Unknown, "Exception was thrown by handler. ClientIsNotConnected")));
    }

    [Fact] void should_report_the_id_the_kernel_forgot() => _eventStore.Connection.Received(1).ReportSessionLost(_registrationIds.Single());
    [Fact] void should_not_retry_the_registration_with_the_stale_connection() => _reconnectWork.ShouldBeEmpty();
}
