// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_stored_secrets_that_cannot_be_read : given.stored_webhooks_with_secrets
{
    void Establish()
    {
        var activePrefix = $"{Encryption.KeyIdPrefix}:{_activeCertificate.Thumbprint}:";
        Store(
            password: $"{activePrefix}not base64",
            token: $"{activePrefix}{Convert.ToBase64String(new byte[256])}",
            clientSecret: StoredSecretWith(EncryptionWith(CreateCertificate("chronicle-specs-retired"))));
    }

    async Task Because() => await Register(StoredSecret);

    [Fact] void should_record_the_password() => _encryption.Decrypt(RecordedPassword()).ShouldEqual(StoredSecret);
    [Fact] void should_record_the_token() => _encryption.Decrypt(RecordedToken()).ShouldEqual(StoredSecret);
    [Fact] void should_record_the_client_secret() => _encryption.Decrypt(RecordedClientSecret()).ShouldEqual(StoredSecret);
}
