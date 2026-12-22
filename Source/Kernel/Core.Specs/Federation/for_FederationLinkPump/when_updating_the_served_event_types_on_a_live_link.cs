// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_updating_the_served_event_types_on_a_live_link : given.a_dialing_link_pump
{
    readonly List<EventTypeId> _servedTypes = [];

    async Task Establish()
    {
        _pullService
            .Read(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ulong>(), Arg.Any<int>(), Arg.Any<IEnumerable<string>>(), Arg.Any<IReadOnlyList<FederationGrant>>())
            .Returns(call =>
            {
                _servedTypes.Add(call.Arg<IReadOnlyList<FederationGrant>>().Single().EventTypes.Single());
                return new FederatedEventBatch(FederatedEventBatchStatus.Ok, LocalEventStore, [], 0, 0);
            });
        _serve.Script.Add(new ServePullRequest { RequestId = 1, FromSequenceNumber = 0, Limit = 10 });
        UseRuntimeDialSettings(DialSettings(true, "type-a"));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenReceived(1);
    }

    async Task Because()
    {
        var originalCall = _serve.CallTokens().Single();
        UseRuntimeDialSettings(DialSettings(true, "type-b"));
        await _dialPump.Step(CancellationToken.None);
        if (originalCall.IsCancellationRequested)
        {
            await _serve.WhenReceived(2);
        }

        UseRuntimeDialSettings(DialSettings(true, "type-b"));
        await _dialPump.Step(CancellationToken.None);
    }

    [Fact] void should_serve_the_new_types_over_the_same_connection() =>
        (_servedTypes.SequenceEqual([new EventTypeId("type-a"), new EventTypeId("type-b")]), _dialClients.Created, _dialClients.Closed).ShouldEqual((true, 1, 0));

    [Fact] void should_keep_the_replacement_call_open_when_settings_are_unchanged() =>
        _serve.CallTokens().Select(_ => _.IsCancellationRequested).SequenceEqual([true, false]).ShouldBeTrue();
}
