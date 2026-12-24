// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Azure;
using Azure.Security.KeyVault.Secrets;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_AzureKeyVaultEncryptionKeyStorage;

[PerFactSpecificationLifecycle]
public class when_reading_a_legacy_fence_fails : Specification
{
    SecretClient _client;
    AzureKeyVaultEncryptionKeyStorage _storage;

    void Establish()
    {
        var authority = Substitute.For<IEncryptionKeyFence>();
        authority.IsDurable.Returns(true);
        authority.ReadFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(EncryptionKeyFenceState.Empty);
        _client = Substitute.For<SecretClient>();
        _storage = new(_client, null, authority);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(408, true)]
    [InlineData(429, true)]
    [InlineData(503, true)]
    [InlineData(400, false)]
    [InlineData(401, false)]
    [InlineData(403, false)]
    public Task should_be_temporary_only_when_the_vault_did_not_answer(int status, bool temporary) =>
        ShouldReport(new RequestFailedException(status, "failed"), temporary);

    [Fact] Task should_be_temporary_when_every_attempt_was() => ShouldReport(new AggregateException(new RequestFailedException(503, "failed"), new TaskCanceledException()), true);
    [Fact] Task should_be_temporary_when_the_request_times_out() => ShouldReport(new TaskCanceledException(), true);

    [Fact]
    async Task should_not_be_temporary_when_the_stored_fence_is_damaged()
    {
        var damaged = SecretModelFactory.KeyVaultSecret(SecretModelFactory.SecretProperties(name: "fence", version: "1"), "not a fence");
        damaged.Properties.Enabled = true;
        _client.GetSecretAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<SecretContentType?>(), Arg.Any<CancellationToken>()).Returns(Response.FromValue(damaged, Substitute.For<Response>()));
        await ShouldBeTemporary(false);
    }

    [Theory]
    [InlineData(503, true)]
    [InlineData(403, false)]
    public async Task should_be_temporary_only_when_the_vault_did_not_answer_the_listing(int status, bool temporary)
    {
        _client.GetPropertiesOfSecretsAsync(Arg.Any<CancellationToken>()).Returns(_ => throw new RequestFailedException(status, "failed"));
        await ShouldBeTemporary(temporary, "Subject_1");
    }

    [Fact]
    async Task should_not_release_an_empty_value_when_the_listing_fails_after_the_fence_was_read()
    {
        HasNoSecrets();
        await ShouldFailTheRelease("Subject_1", () => _client.GetPropertiesOfSecretsAsync(Arg.Any<CancellationToken>()).Returns(_ => throw new RequestFailedException(503, "failed")));
    }

    [Fact]
    async Task should_not_release_an_empty_value_when_the_key_read_times_out_after_the_fence_was_read()
    {
        HasNoSecrets();
        await ShouldFailTheRelease("subject", () => SecretReadsFailWith(new TaskCanceledException()));
    }

    void HasNoSecrets()
    {
        SecretReadsFailWith(new RequestFailedException(404, "absent"));
        _client.GetPropertiesOfSecretsAsync(Arg.Any<CancellationToken>()).Returns(AsyncPageable<SecretProperties>.FromPages([]));
    }

    async Task ShouldFailTheRelease(EncryptionKeyIdentifier identifier, Action goOffline)
    {
        var fenceWasRead = false;
        var storage = Substitute.For<IEncryptionKeyStorage>();
        storage.GetErasureForRelease("store", "default", identifier).Returns(async _ =>
        {
            var fence = await _storage.GetErasureForRelease("store", "default", identifier);
            fenceWasRead = true;
            goOffline();
            return fence;
        });
        storage.TryGetLatestFor("store", "default", identifier).Returns(_ => _storage.TryGetLatestFor("store", "default", identifier));

        var failure = await Catch.Exception(() => ReleaseKeys.TryGetForReleaseOrEmpty(storage, "store", "default", identifier));
        fenceWasRead.ShouldBeTrue();
        failure.ShouldBeOfExactType<EncryptionKeyStoreNotResponding>();
    }

    void SecretReadsFailWith(Exception cause) =>
        _client.GetSecretAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<SecretContentType?>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<Response<KeyVaultSecret>>(cause));

    async Task ShouldReport(Exception cause, bool temporary)
    {
        SecretReadsFailWith(cause);
        await ShouldBeTemporary(temporary);
    }

    async Task ShouldBeTemporary(bool temporary)
    {
        await ShouldBeTemporary(temporary, "subject");

        // Not a canonical earlier name, so the names are resolved against the vault before the fence is read.
        await ShouldBeTemporary(temporary, "Subject_1");
    }

    async Task ShouldBeTemporary(bool temporary, EncryptionKeyIdentifier identifier)
    {
        var failure = await Catch.Exception(() => _storage.TryGetLatestFor("store", "default", identifier));
        failure.ShouldNotBeNull();
        (failure is EncryptionKeyFenceUnavailable { IsTemporary: true } or EncryptionKeyStoreNotResponding).ShouldEqual(temporary);
    }
}
