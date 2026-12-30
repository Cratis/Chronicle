// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_AzureKeyVaultSecrets;

public class when_keeping_secrets : Specification
{
    const string Value = "the-value-held-by-key-vault";

    InMemorySecretVault _vault;
    AzureKeyVaultSecrets _secrets;
    string _global;
    string _store;
    string _namespace;
    string _otherStoreSameName;
    IReadOnlyList<SecretEntry> _forOrders;
    IReadOnlyList<SecretEntry> _forBilling;
    bool _removed;
    bool _removedAgain;
    string _afterRemoval;
    Exception _held;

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
        _otherStoreSameName = await _secrets.Get(SecretAddress.ForEventStore("billing", "api-key"));
        _forOrders = await _secrets.List("orders");
        _forBilling = await _secrets.List("billing");
        _removed = await _secrets.Remove(SecretAddress.ForEventStore("orders", "api-key"));
        _removedAgain = await _secrets.Remove(SecretAddress.ForEventStore("orders", "api-key"));
        _afterRemoval = await _secrets.Get(SecretAddress.ForEventStore("orders", "api-key"));
        _vault.RecoverableDeletedSecretHoldsTheName = true;
        _held = await Catch.Exception(() => _secrets.Set(SecretAddress.Global("held"), Value));
    }

    [Fact] void should_keep_a_global_secret() => _global.ShouldEqual(Value);
    [Fact] void should_keep_an_event_store_secret() => _store.ShouldEqual(Value);
    [Fact] void should_keep_a_namespace_secret() => _namespace.ShouldEqual(Value);
    [Fact] void should_keep_event_stores_apart() => _otherStoreSameName.ShouldBeNull();
    [Fact] void should_use_names_key_vault_accepts() => _vault.Secrets.Keys.ShouldContainOnly(_vault.Secrets.Keys.Where(_ => _.Length <= 127 && _.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')));
    [Fact] void should_not_put_the_name_of_the_secret_in_the_vault_name() => _vault.Secrets.Keys.ShouldContainOnly(_vault.Secrets.Keys.Where(_ => !_.Contains("api-key", StringComparison.Ordinal)));
    [Fact] void should_list_global_event_store_and_namespace_secrets() => _forOrders.Select(_ => $"{_.Address.Scope}:{_.Address.Namespace}:{_.Address.Name}").Order().ShouldEqual(["EventStore::api-key", "Global::shared", "Namespace:tenant a/b:tenant-key"]);
    [Fact] void should_not_list_another_event_stores_secrets() => _forBilling.Select(_ => _.Address.Name).Order().ShouldEqual(["billing-key", "shared"]);
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_no_longer_find_a_removed_secret() => _afterRemoval.ShouldBeNull();
    [Fact] void should_refuse_a_name_held_by_a_recoverable_deleted_secret() => _held.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_name_the_secret_but_not_the_value_when_refusing() => _held.Message.ShouldContain("'held'");
    [Fact] void should_not_put_the_value_in_the_refusal() => _held.Message.ShouldNotContain(Value);
}
