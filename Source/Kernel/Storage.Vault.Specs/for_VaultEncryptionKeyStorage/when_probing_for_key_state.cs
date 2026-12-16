// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;
using context = Cratis.Chronicle.Storage.Vault.for_VaultEncryptionKeyStorage.when_probing_for_key_state.context;

namespace Cratis.Chronicle.Storage.Vault.for_VaultEncryptionKeyStorage;

[Collection(VaultCollection.Name)]
public class when_probing_for_key_state(context ctx) : IClassFixture<context>
{
    public class context(VaultFixture fixture) : given.a_vault_encryption_key_storage(fixture)
    {
        public bool FoundGuard;
        public bool FoundAbsent;

        public override async ValueTask InitializeAsync()
        {
            await base.InitializeAsync();
            var raw = new given.raw_vault(Fixture.VaultAddress);
            await raw.Write($"{_eventStore}/default/guarded/erasure", new Dictionary<string, object> { ["marker"] = true });

            IEncryptionKeyStorage storage = _storage;
            FoundGuard = await storage.HasKeyStateFor(_eventStore, _namespace, "guarded");
            FoundAbsent = await storage.HasKeyStateFor(_eventStore, _namespace, "not-stored");
        }
    }

    [Fact] void should_distinguish_an_earlier_guard_from_absence() => (ctx.FoundGuard, ctx.FoundAbsent).ShouldEqual((true, false));
}
