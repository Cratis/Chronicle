// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_fails;

public class and_the_session_is_lost : given.a_reducer_whose_stream_completes
{
    async Task Because()
    {
        await _reducers.Register();
        _eventStore.Connection.Lifecycle.ConnectionId.Returns(ConnectionId.New());
        await FailTheRegisteredStreamAndRunTheCapturedWork(new RpcException(new Status(StatusCode.FailedPrecondition, "ClientIsNotConnected")));
    }

    [Fact] void should_report_the_id_the_kernel_forgot() => _eventStore.Connection.Received(1).ReportSessionLost(_registrationIds.Single());
    [Fact] void should_not_schedule_a_re_registration() => _reconnectWork.ShouldBeEmpty();
    [Fact] void should_not_register_again() => _registrationsAfterCompletion.ShouldEqual(0);
}
