// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Storage.Vault.for_VaultKeyStoreMigrator.given;

namespace Cratis.Chronicle.Storage.Vault.for_VaultSecrets;

public class when_keeping_secrets : Specification
{
    const string Value = "the-value-held-by-vault";

    InMemoryVaultSecretStore _vault;
    VaultSecrets _secrets;
    string _global;
    string _store;
    string _namespace;
    string _replaced;
    IReadOnlyList<SecretEntry> _forOrders;
    IReadOnlyList<SecretEntry> _forBilling;
    int _orderPaths;
    bool _removed;
    bool _removedAgain;
    string _afterRemoval;
    string _otherStoreSameName;

    async Task Because()
    {
        _vault = new();
        _secrets = new(_vault, TimeProvider.System);
        await _secrets.Set(SecretAddress.Global("shared"), Value);
        await _secrets.Set(SecretAddress.ForEventStore("orders", "api-key"), "first");
        await _secrets.Set(SecretAddress.ForEventStore("orders", "api-key"), Value);
        await _secrets.Set(SecretAddress.ForNamespace("orders", "tenant a/b", "tenant-key"), Value);
        await _secrets.Set(SecretAddress.ForEventStore("billing", "billing-key"), Value);
        _global = await _secrets.Get(SecretAddress.Global("shared"));
        _store = await _secrets.Get(SecretAddress.ForEventStore("orders", "api-key"));
        _namespace = await _secrets.Get(SecretAddress.ForNamespace("orders", "tenant a/b", "tenant-key"));
        _replaced = _store;
        _otherStoreSameName = await _secrets.Get(SecretAddress.ForEventStore("billing", "api-key"));
        _orderPaths = _vault.Paths.Count(_ => _.Contains("/stores/orders/", StringComparison.Ordinal));
        _forOrders = await _secrets.List("orders");
        _forBilling = await _secrets.List("billing");
        _removed = await _secrets.Remove(SecretAddress.ForEventStore("orders", "api-key"));
        _removedAgain = await _secrets.Remove(SecretAddress.ForEventStore("orders", "api-key"));
        _afterRemoval = await _secrets.Get(SecretAddress.ForEventStore("orders", "api-key"));
    }

    [Fact] void should_keep_a_global_secret() => _global.ShouldEqual(Value);
    [Fact] void should_keep_an_event_store_secret() => _store.ShouldEqual(Value);
    [Fact] void should_keep_a_namespace_secret_whose_name_needs_escaping() => _namespace.ShouldEqual(Value);
    [Fact] void should_replace_a_secret_of_the_same_scope_and_name() => _replaced.ShouldEqual(Value);
    [Fact] void should_keep_event_stores_apart() => _otherStoreSameName.ShouldBeNull();
    [Fact] void should_keep_the_secrets_beneath_a_directory_of_their_own() => _vault.Paths.ShouldContainOnly(_vault.Paths.Where(_ => _.StartsWith("k1/~secrets/", StringComparison.Ordinal)));
    [Fact] void should_keep_event_stores_in_separate_directories() => _orderPaths.ShouldEqual(2);
    [Fact] void should_list_global_event_store_and_namespace_secrets() => _forOrders.Select(_ => $"{_.Address.Scope}:{_.Address.Namespace}:{_.Address.Name}").Order().ShouldEqual(["EventStore::api-key", "Global::shared", "Namespace:tenant a/b:tenant-key"]);
    [Fact] void should_not_list_another_event_stores_secrets() => _forBilling.Select(_ => _.Address.Name).Order().ShouldEqual(["billing-key", "shared"]);
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_no_longer_find_a_removed_secret() => _afterRemoval.ShouldBeNull();
}
