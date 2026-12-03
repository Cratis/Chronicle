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
        FailTheFirstStream(error);
        foreach (var work in _reconnectWork.ToArray())
        {
            await work();
        }
    }

    [Fact] void should_report_the_refused_id() => _eventStore.Connection.Received(1).ReportRefusal(_registrationIds[0]);
    [Fact] void should_retry_on_the_same_id() => _registrationIds.ShouldEqual([_registrationIds[0], _registrationIds[0]]);
    [Fact] void should_not_report_a_lost_session() => _eventStore.Connection.DidNotReceive().ReportSessionLost(Arg.Any<ConnectionId>());
}
