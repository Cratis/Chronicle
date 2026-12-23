// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Azure;
using Azure.Security.KeyVault.Secrets;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Compliance;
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

    async Task ShouldReport(Exception cause, bool temporary)
    {
        _client.GetSecretAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<SecretContentType?>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<Response<KeyVaultSecret>>(cause));
        await ShouldBeTemporary(temporary);
    }

    async Task ShouldBeTemporary(bool temporary)
    {
        var failure = await Catch.Exception(() => _storage.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"));
        failure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
        ((EncryptionKeyFenceUnavailable)failure).IsTemporary.ShouldEqual(temporary);
    }
}
