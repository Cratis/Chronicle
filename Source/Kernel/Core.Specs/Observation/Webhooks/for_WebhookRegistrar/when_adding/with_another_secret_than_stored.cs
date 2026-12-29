// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_another_secret_than_stored : given.stored_webhooks_with_secrets
{
    const string NewSecret = "changed";

    async Task Because() => await Register(NewSecret);

    [Fact] void should_record_the_new_password() => _encryption.Decrypt(RecordedPassword()).ShouldEqual(NewSecret);
    [Fact] void should_record_the_new_token() => _encryption.Decrypt(RecordedToken()).ShouldEqual(NewSecret);
    [Fact] void should_record_the_new_client_secret() => _encryption.Decrypt(RecordedClientSecret()).ShouldEqual(NewSecret);
}
