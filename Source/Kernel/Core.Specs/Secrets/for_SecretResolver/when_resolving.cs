// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Secrets.given;

namespace Cratis.Chronicle.Secrets.for_SecretResolver;

public class when_resolving : Specification
{
    InMemorySecretStore _store;
    SecretResolver _resolver;
    string _fromNamespace;
    string _fromAnotherNamespace;
    string _fromEventStore;
    string _fromGlobal;
    string _otherStore;
    Exception _missing;
    bool _existsInNamespaceOnly;
    bool _existsNowhere;
    bool _existsOnlyInAnotherStore;

    async Task Because()
    {
        _store = new();
        _resolver = new(_store);
        await _store.Set(SecretAddress.Global("key"), "global-value");
        await _store.Set(SecretAddress.ForEventStore("orders", "key"), "store-value");
        await _store.Set(SecretAddress.ForNamespace("orders", "tenant-a", "key"), "namespace-value");
        await _store.Set(SecretAddress.Global("only-global"), "g");
        await _store.Set(SecretAddress.ForNamespace("orders", "tenant-a", "namespace-only"), "n");
        await _store.Set(SecretAddress.ForEventStore("billing", "billing-only"), "b");

        _fromNamespace = await _resolver.Resolve("orders", "tenant-a", "key");
        _fromAnotherNamespace = await _resolver.Resolve("orders", "tenant-b", "key");
        _fromEventStore = await _resolver.Resolve("orders", null, "key");
        _fromGlobal = await _resolver.Resolve("orders", "tenant-a", "only-global");
        _otherStore = await _resolver.Resolve("billing", "tenant-a", "key");
        _missing = await Catch.Exception(() => _resolver.Resolve("orders", "tenant-a", "not-stored"));
        _existsInNamespaceOnly = await _resolver.Exists("orders", "namespace-only");
        _existsNowhere = await _resolver.Exists("orders", "not-stored");
        _existsOnlyInAnotherStore = await _resolver.Exists("orders", "billing-only");
    }

    [Fact] void should_prefer_the_namespace_secret() => _fromNamespace.ShouldEqual("namespace-value");
    [Fact] void should_fall_back_to_the_event_store_secret_in_another_namespace() => _fromAnotherNamespace.ShouldEqual("store-value");
    [Fact] void should_use_the_event_store_secret_when_there_is_no_namespace() => _fromEventStore.ShouldEqual("store-value");
    [Fact] void should_fall_back_to_the_global_secret() => _fromGlobal.ShouldEqual("g");
    [Fact] void should_not_see_the_secrets_of_another_event_store() => _otherStore.ShouldEqual("global-value");
    [Fact] void should_fail_for_a_secret_that_is_not_stored() => _missing.ShouldBeOfExactType<SecretNotFound>();
    [Fact] void should_name_the_missing_secret() => _missing.Message.ShouldContain("'not-stored'");
    [Fact] void should_see_a_secret_stored_in_any_namespace_of_the_event_store() => _existsInNamespaceOnly.ShouldBeTrue();
    [Fact] void should_not_see_a_secret_that_is_not_stored() => _existsNowhere.ShouldBeFalse();
    [Fact] void should_not_see_a_secret_of_another_event_store() => _existsOnlyInAnotherStore.ShouldBeFalse();
}
