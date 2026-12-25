// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_releasing_for_update;

[PerFactSpecificationLifecycle] // Each fact changes the key store or the stored state.
public class and_the_key_store_answers : given.protected_state_and_a_key_store_that_can_fail
{
    [Fact]
    public async Task should_release_the_values() =>
        Json(await ReleaseForUpdate()).ShouldEqual(Json(Plain("ada@example.com", "subject-secret", "global-secret")));

    [Fact]
    public Task should_release_empty_values_when_the_keys_are_missing()
    {
        _keysAreMissing = true;
        return ShouldReleaseEmptyValues();
    }

    [Fact]
    public Task should_release_empty_values_when_the_keys_are_erased()
    {
        _keysAreErased = true;
        return ShouldReleaseEmptyValues();
    }

    [Fact]
    public Task should_release_empty_values_when_they_cannot_be_decrypted()
    {
        var properties = (IDictionary<string, object?>)_state;
        foreach (var property in new[] { "email", "apiKey", "license" })
        {
            var encrypted = Convert.FromBase64String((string)properties[property]!);
            encrypted[^(EncryptionEnvelope.SignatureSize + 1)] ^= 1; // The last encrypted byte, before the signature.
            properties[property] = Convert.ToBase64String(encrypted);
        }

        return ShouldReleaseEmptyValues();
    }

    async Task ShouldReleaseEmptyValues()
    {
        var expected = Json(Plain(string.Empty, string.Empty, string.Empty));

        Json(await ReleaseForUpdate()).ShouldEqual(expected);
        Json(await Release()).ShouldEqual(expected);
    }
}
