// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Core.Specs.Patches.for_EncryptExternalServiceCredentials.when_applying_up;

public class and_credentials_are_stored_as_plain_text : given.a_store_with_services
{
    async Task Because()
    {
        await _patch.Up();
        await _patch.Up();
    }

    [Fact] void should_save_only_the_service_with_a_plain_text_credential() => _saved.Select(_ => _.Id.Value).Distinct().ShouldContainOnly("plain");
    [Fact] void should_encrypt_its_password() => ExternalServiceSecrets.IsEncrypted(_saved[0].Endpoint.Http!.Authorization.AsT0.Password.Value).ShouldBeTrue();
    [Fact] void should_keep_the_password_readable() => _secrets.Reveal(_saved[0]).Endpoint.Http!.Authorization.AsT0.Password.Value.ShouldEqual("plain-password");
    [Fact] void should_run_after_the_released_version() => (_patch.Version > new Cratis.Choreography.Patching.SemanticVersion(19, 282, 0)).ShouldBeTrue();
}
