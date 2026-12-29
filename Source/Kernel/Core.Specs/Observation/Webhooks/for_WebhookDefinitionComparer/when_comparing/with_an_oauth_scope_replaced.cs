// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookDefinitionComparer.when_comparing;

public class with_an_oauth_scope_replaced : given.a_stored_webhook
{
    WebhookDefinitionComparisonResult _result;

    async Task Because() => _result = await Compare(
        new OAuthAuthorization("https://authority.example", "client", "value") { Scope = "events" },
        new OAuthAuthorization("https://authority.example", "client", "value") { Scope = "other" });

    [Fact] void should_detect_the_change() => _result.Result.ShouldEqual(WebhookDefinitionCompareResult.Different);
    [Fact] void should_identify_the_authorization_change() => _result.ChangedProperties!.AuthorizationChanged.ShouldBeTrue();
    [Fact] void should_affect_delivered_events() => _result.ChangedProperties!.AffectsDeliveredEvents.ShouldBeTrue();
}
