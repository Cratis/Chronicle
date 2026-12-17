// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;
using VaultSharp;
using VaultSharp.V1.Commons;

namespace Cratis.Chronicle.Storage.Vault.for_VaultEncryptionKeyStorage.when_vault_does_not_answer;

public class when_writing : Specification
{
    static readonly TimeSpan _budget = TimeSpan.FromMilliseconds(100);

    Task _save = default!;

    void Because()
    {
        var client = Substitute.For<IVaultClient>();
        var engine = client.V1.Secrets.KeyValue.V2;
        engine.ReadSecretAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => new TaskCompletionSource<Secret<SecretData>>().Task);
        engine.ReadSecretPathsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => new TaskCompletionSource<Secret<ListInfo>>().Task);
        var storage = new VaultEncryptionKeyStorage(client, readBudget: _budget);
        _save = storage.SaveFor("store", "ns", "id", new EncryptionKey([1], [2]));
    }

    [Fact] async Task should_not_bound_the_write() => (await Catch.Exception(() => _save.WaitAsync(_budget * 5))).ShouldBeOfExactType<TimeoutException>();
}
