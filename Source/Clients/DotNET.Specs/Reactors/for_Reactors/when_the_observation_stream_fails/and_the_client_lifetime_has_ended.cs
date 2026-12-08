// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_fails;

public class and_the_client_lifetime_has_ended : given.a_reactor_whose_stream_completes
{
    async Task Because()
    {
        await _reactors.Register();
        await _clientLifetime.CancelAsync();
        FailTheFirstStream(new ObjectDisposedException("GrpcChannel"));
        foreach (var work in _reconnectWork.ToArray())
        {
            await work().WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact] void should_not_schedule_a_re_registration() => _reconnectWork.ShouldBeEmpty();
    [Fact] void should_not_register_again() => _registrationsAfterCompletion.ShouldEqual(0);
    [Fact] void should_not_report_a_refusal() => _eventStore.Connection.DidNotReceive().ReportRefusal(Arg.Any<ConnectionId>());
    [Fact] void should_not_log_an_error() => HasErrorLog().ShouldBeFalse();
}
