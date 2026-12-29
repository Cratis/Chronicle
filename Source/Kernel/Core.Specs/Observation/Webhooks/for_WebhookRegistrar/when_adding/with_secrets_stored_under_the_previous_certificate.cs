// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.when_adding;

public class with_secrets_stored_under_the_previous_certificate : given.stored_webhooks_with_secrets
{
    void Establish()
    {
        var beforeTheRotation = EncryptionWith(_previousCertificate);
        Store(StoredSecretWith(beforeTheRotation), StoredSecretWith(beforeTheRotation), StoredSecretWith(beforeTheRotation));
    }

    async Task Because() => await Register(StoredSecret);

    [Fact] void should_move_the_password_to_the_active_certificate() => DecryptWithOnlyTheActiveCertificate(RecordedPassword()).ShouldEqual(StoredSecret);
    [Fact] void should_move_the_token_to_the_active_certificate() => DecryptWithOnlyTheActiveCertificate(RecordedToken()).ShouldEqual(StoredSecret);
    [Fact] void should_move_the_client_secret_to_the_active_certificate() => DecryptWithOnlyTheActiveCertificate(RecordedClientSecret()).ShouldEqual(StoredSecret);

    string DecryptWithOnlyTheActiveCertificate(string value) => EncryptionWith(_activeCertificate).Decrypt(value);
}
