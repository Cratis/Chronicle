// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_fails;

public class and_the_stream_is_refused : given.a_reactor_whose_stream_completes
{
    async Task Because()
    {
        var error = new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller."));
        await _reactors.Register();
        _eventStore.Connection.Lifecycle.ConnectionId.Returns(ConnectionId.New());
        FailTheFirstStream(error);
        foreach (var work in _reconnectWork.ToArray())
        {
            await work();
        }
    }

    [Fact] void should_report_the_id_used_to_open_the_stream() => _eventStore.Connection.Received(1).ReportSessionLost(_registrationIds[0]);
    [Fact] void should_report_loss_only_once() => _eventStore.Connection.Received(1).ReportSessionLost(Arg.Any<ConnectionId>());
    [Fact] void should_not_schedule_a_re_registration() => _reconnectWork.Count.ShouldEqual(0);
    [Fact] void should_not_reopen_the_stream() => _registrationIds.Count.ShouldEqual(1);
    [Fact] void should_not_report_a_refusal() => _eventStore.Connection.DidNotReceive().ReportRefusal(Arg.Any<ConnectionId>());
}
