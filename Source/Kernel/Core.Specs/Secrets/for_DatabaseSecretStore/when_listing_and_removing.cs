// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets.for_DatabaseSecretStore;

public class when_listing_and_removing : given.a_database_secret_store
{
    IReadOnlyList<SecretEntry> _forOrders;
    IReadOnlyList<SecretEntry> _forBilling;
    bool _removed;
    bool _removedAgain;
    string _afterRemoval;

    async Task Because()
    {
        await _store.Set(SecretAddress.Global("shared"), Value);
        await _store.Set(SecretAddress.ForEventStore("orders", "orders-key"), Value);
        await _store.Set(SecretAddress.ForNamespace("orders", "tenant-a", "tenant-key"), Value);
        await _store.Set(SecretAddress.ForEventStore("billing", "billing-key"), Value);
        _forOrders = await _store.List("orders");
        _forBilling = await _store.List("billing");
        _removed = await _store.Remove(SecretAddress.ForEventStore("orders", "orders-key"));
        _removedAgain = await _store.Remove(SecretAddress.ForEventStore("orders", "orders-key"));
        _afterRemoval = await _store.Get(SecretAddress.ForEventStore("orders", "orders-key"));
    }

    [Fact] void should_list_global_store_and_namespace_secrets_of_the_event_store() => _forOrders.Select(_ => _.Address.Name).Order().ShouldEqual(["orders-key", "shared", "tenant-key"]);
    [Fact] void should_not_list_the_secrets_of_other_event_stores() => _forBilling.Select(_ => _.Address.Name).Order().ShouldEqual(["billing-key", "shared"]);
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_no_longer_find_it() => _afterRemoval.ShouldBeNull();
}
