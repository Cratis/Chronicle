// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_a_token_longer_than_the_certificate : given.stored_webhooks_with_secrets
{
    string _jwt;

    void Establish() => _jwt = "eyJhbGciOiJSUzI1NiJ9." + new string('j', 1500) + ".signature";

    async Task Because() => await Register(_jwt);

    [Fact] void should_record_the_token_as_an_envelope() => RecordedToken().StartsWith(Security.Encryption.EnvelopePrefix + ":", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_record_the_token_that_reads_back() => _encryption.Decrypt(RecordedToken()).ShouldEqual(_jwt);
    [Fact] void should_not_record_the_token_in_clear_text() => RecordedToken().ShouldNotContain("jjjj");
}
