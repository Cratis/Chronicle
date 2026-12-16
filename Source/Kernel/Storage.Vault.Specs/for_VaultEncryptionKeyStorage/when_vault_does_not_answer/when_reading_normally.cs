// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.Commons;

namespace Cratis.Chronicle.Storage.Vault.for_VaultEncryptionKeyStorage.when_vault_does_not_answer;

public class when_reading_normally : Specification
{
    bool _has;
    object? _key = new();

    async Task Because()
    {
        var client = Substitute.For<IVaultClient>();
        var engine = client.V1.Secrets.KeyValue.V2;
        engine.ReadSecretAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns<Task<Secret<SecretData>>>(_ => throw new VaultApiException(HttpStatusCode.NotFound, "no value"));
        engine.ReadSecretPathsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns<Task<Secret<ListInfo>>>(_ => throw new VaultApiException(HttpStatusCode.NotFound, "no value"));
        var storage = new VaultEncryptionKeyStorage(client);
        _key = await storage.TryGetFor("store", "ns", "id");
        _has = await storage.HasFor("store", "ns", "id");
    }

    [Fact] void should_report_the_key_as_absent() => _key.ShouldBeNull();
    [Fact] void should_report_that_it_does_not_exist() => _has.ShouldBeFalse();
}
