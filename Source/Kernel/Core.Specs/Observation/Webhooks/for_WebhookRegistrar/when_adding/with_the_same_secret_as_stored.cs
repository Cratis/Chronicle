// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_the_same_secret_as_stored : given.stored_webhooks_with_secrets
{
    async Task Because() => await Register(StoredSecret);

    [Fact] void should_record_nothing_for_the_password() => _appended.ContainsKey(BasicWebhook).ShouldBeFalse();
    [Fact] void should_record_nothing_for_the_token() => _appended.ContainsKey(BearerWebhook).ShouldBeFalse();
    [Fact] void should_record_nothing_for_the_client_secret() => _appended.ContainsKey(OAuthWebhook).ShouldBeFalse();
}
