// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.EventSequences;
using ContractWebhookDefinition = Cratis.Chronicle.Contracts.Observation.Webhooks.WebhookDefinition;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_existing_webhook_and_authorization_removed : given.a_webhook_registrar
{
    IEventSequence _eventSequence;
    IWebhooks _webhooksGrain;
    IEnumerable<ContractWebhookDefinition> _webhooks;

    void Establish()
    {
        _eventSequence = AnEventSequenceThatAppendsSuccessfully();
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(_eventSequence);

        var existingDefinition = new WebhookDefinition(
            "test-webhook",
            WebhookOwner.Client,
            "event-sequence-id",
            [],
            new WebhookTarget(new WebhookTargetUrl("https://example.com/webhook"), new BasicAuthorization(new Username("test-user"), new Password("stored")), new Dictionary<string, string>()),
            false,
            true);

        _webhooksGrain = Substitute.For<IWebhooks>();
        _webhooksGrain.GetWebhookDefinitions().Returns([existingDefinition]);
        _grainFactory.GetGrain<IWebhooks>(Arg.Any<string>()).Returns(_webhooksGrain);

        var changedProperties = new WebhookDefinitionChangedProperties(
            EventTypesChanged: false,
            TargetUrlChanged: true,
            TargetHeadersChanged: false,
            AuthorizationChanged: true,
            IsReplayableChanged: false,
            IsActiveChanged: false,
            OwnerChanged: false,
            EventSequenceIdChanged: false);

        _webhookDefinitionComparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.Different, changedProperties));

        _webhooks =
            [
                new ContractWebhookDefinition
                {
                    Identifier = "test-webhook",
                    IsActive = true,
                    Target = new Contracts.Observation.Webhooks.WebhookTarget
                    {
                        Url = "https://example.com/webhook",
                        Headers = new Dictionary<string, string>()
                    }
                }
            ];
    }

    async Task Because() => await _registrar.Add("test-event-store", _webhooks);

    [Fact] void should_clear_authorization_before_retargeting() =>
        _eventSequence.ReceivedCalls()
            .Where(_ => _.GetMethodInfo().Name == "Append")
            .Select(_ => _.GetArguments()[1]!.GetType())
            .SequenceEqual([typeof(AuthorizationClearedForWebhook), typeof(TargetUrlSetForWebhook)]).ShouldBeTrue();

    [Fact] void should_append_authorization_cleared_event() =>
        _eventSequence.Received(1).Append(
            Arg.Is<EventSourceId>(id => id.Value == "test-webhook"),
            Arg.Any<AuthorizationClearedForWebhook>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());
}
