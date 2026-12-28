// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_new_certificate_arrives_with_new_dial_settings : given.a_dialing_link_pump
{
    const string NewStore = "new-local";

    async Task Establish()
    {
        UseRuntimeDialSettings(DialSettings(true, "type-a", "type-b"));
        _serve.Script.Add(new ServePullRequest { RequestId = 1, FromSequenceNumber = 0, Limit = 10 });
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        _pull.Enqueue(given.FakePull.Batch("remote", 1, 1, given.FakePull.Event(0)));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenReceived(1);

        var dial = new FederationDialOptions
        {
            Enabled = true,
            EventStore = NewStore,
            LogicalSource = "logical-source",
            Serve = true,
            ServeEventTypes = ["type-b"]
        };
        UseRuntimeDialSettings(dial);
        _registry.GetBindings().Returns(Task.FromResult<IReadOnlyList<FederationBindingState>>([FederationDial.Binding(dial)!]));
        _dialClients.Serial = "serial-2";
        _clock.Advance(_timing.PollInterval);
    }

    async Task Because()
    {
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenReceived(2);
    }

    [Fact] void should_deliver_to_the_new_target_store() => _inbox.Targets.Single().EventStore.ShouldEqual(NewStore);

    [Fact] void should_serve_only_the_new_event_types()
    {
        var arguments = _pullService.ReceivedCalls().Last().GetArguments();
        var grant = arguments.OfType<IReadOnlyList<FederationGrant>>().Single().Single();
        ((string)arguments[1]!, grant.EventTypes.SequenceEqual([new EventTypeId("type-b")])).ShouldEqual((NewStore, true));
    }
}
