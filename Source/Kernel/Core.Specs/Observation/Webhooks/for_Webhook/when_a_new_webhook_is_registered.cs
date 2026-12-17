// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Microsoft.Extensions.Options;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook;

public class when_a_new_webhook_is_registered : Specification
{
    Webhook _grain;
    TestKitSilo _silo;
    IStorage<WebhookDefinition> _stateStorage;
    WebhookDefinition _definition;
    Exception _error;

    async Task Establish()
    {
        _silo = new TestKitSilo();

        var definitionComparer = Substitute.For<IWebhookDefinitionComparer>();
        definitionComparer
            .Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.New, null));
        _silo.AddService(definitionComparer);

        var options = Substitute.For<IOptions<ChronicleOptions>>();
        options.Value.Returns(new ChronicleOptions { Observers = new Observers { ReplayOnDefinitionChange = true } });
        _silo.AddService(options);

        var namespacesGrain = Substitute.For<INamespaces>();
        namespacesGrain.GetAll().Returns([]);
        _silo.AddProbe(_ => namespacesGrain);

        // A webhook that was never stored starts from the state the runtime creates without a constructor: every field is null.
        _stateStorage = Substitute.For<IStorage<WebhookDefinition>>();
        _stateStorage.State = (WebhookDefinition)RuntimeHelpers.GetUninitializedObject(typeof(WebhookDefinition));
        _silo.Options.StorageFactory = _ => _stateStorage;

        _definition = new(
            "test-webhook",
            WebhookOwner.Client,
            "event-sequence-id",
            [],
            new WebhookTarget(new WebhookTargetUrl("https://example.com/webhook"), WebhookAuthorization.None, new Dictionary<string, string>()),
            false,
            true);

        _grain = await _silo.CreateGrainAsync<Webhook>(new WebhookKey("test-webhook", "test-event-store").ToString());
    }

    async Task Because() => _error = await Catch.Exception(() => _grain.SetDefinition(_definition));

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] async Task should_hold_the_registered_definition() => (await _grain.GetDefinition()).ShouldEqual(_definition);
    [Fact] async Task should_store_the_definition() => await _stateStorage.Received(1).WriteStateAsync();
}
