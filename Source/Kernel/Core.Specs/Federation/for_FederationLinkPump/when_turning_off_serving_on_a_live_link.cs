// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_turning_off_serving_on_a_live_link : given.a_dialing_link_pump
{
    async Task Establish()
    {
        _subscriptions.Subscriptions.Clear();
        UseRuntimeDialSettings(DialSettings(serve: true));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
    }

    async Task Because()
    {
        UseRuntimeDialSettings(DialSettings(serve: false));
        await _dialPump.Step(CancellationToken.None);
    }

    [Fact] void should_stop_serving_without_closing_the_connection() =>
        (_serve.CallTokens().Single().IsCancellationRequested, _dialClients.Created, _dialClients.Closed).ShouldEqual((true, 1, 0));
}
