// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_narrowing_the_served_event_types_during_a_denial : given.a_dialing_link_pump
{
    async Task Establish()
    {
        UseRuntimeDialSettings(DialSettings(true, "type-a", "type-b"));
        _serve.Script.Add(new ServePullRequest { RequestId = 1, FromSequenceNumber = 0, Limit = 10 });
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenReceived(1);
        UseRuntimeDialSettings(DialSettings(true, "type-b"));
        _clock.Advance(_timing.DeniedServingCheckInterval);
    }

    async Task Because()
    {
        await _dialPump.Step(CancellationToken.None);
        if (_serve.CallTokens()[0].IsCancellationRequested)
        {
            await _serve.WhenReceived(2);
        }
    }

    [Fact] void should_serve_only_the_remaining_type()
    {
        var arguments = _pullService.ReceivedCalls().Last().GetArguments();
        var grant = arguments.OfType<IReadOnlyList<FederationGrant>>().Single().Single();
        grant.EventTypes.SequenceEqual([new EventTypeId("type-b")]).ShouldBeTrue();
    }

    [Fact] void should_keep_the_connection_without_pulling() =>
        (_pull.Requests.Count, _dialClients.Closed).ShouldEqual((1, 0));
}
