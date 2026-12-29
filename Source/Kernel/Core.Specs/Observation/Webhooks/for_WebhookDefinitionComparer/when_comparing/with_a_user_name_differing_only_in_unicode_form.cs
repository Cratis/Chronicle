// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookDefinitionComparer.when_comparing;

public class with_a_user_name_differing_only_in_unicode_form : given.a_stored_webhook
{
    WebhookDefinitionComparisonResult _result;

    async Task Because() => _result = await Compare(new BasicAuthorization("caf\u00e9", "value"), new BasicAuthorization("cafe\u0301", "value"));

    [Fact] void should_detect_the_change() => _result.Result.ShouldEqual(WebhookDefinitionCompareResult.Different);
    [Fact] void should_identify_the_authorization_change() => _result.ChangedProperties!.AuthorizationChanged.ShouldBeTrue();
}
