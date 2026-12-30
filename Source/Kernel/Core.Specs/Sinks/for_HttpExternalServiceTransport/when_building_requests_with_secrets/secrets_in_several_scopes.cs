// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class secrets_in_several_scopes : given.a_service_with_secrets
{
    string _forTenantA;
    string _forTenantB;
    string _globalOnlyForOthers;

    async Task Because()
    {
        StoreTheSecrets();
        await _secrets.Set(SecretAddress.ForNamespace("crm", "tenant-a", "orders-api-key"), "the-tenant-a-value");
        await _secrets.Set(SecretAddress.Global("orders-api-key"), "the-global-value");
        await _transport.Remove("Delete", "c-1", _call, CancellationToken.None);
        _forTenantA = _request.Headers.GetValues("X-Api-Key").Single();
        await _transport.Remove("Delete", "c-1", _call with { Namespace = "tenant-b" }, CancellationToken.None);
        _forTenantB = _request.Headers.GetValues("X-Api-Key").Single();
        await _secrets.Remove(SecretAddress.ForEventStore("crm", "orders-api-key"));
        await _transport.Remove("Delete", "c-1", _call with { Namespace = "tenant-b" }, CancellationToken.None);
        _globalOnlyForOthers = _request.Headers.GetValues("X-Api-Key").Single();
    }

    [Fact] void should_use_the_namespace_secret() => _forTenantA.ShouldEqual("the-tenant-a-value");
    [Fact] void should_use_the_event_store_secret_in_another_namespace() => _forTenantB.ShouldEqual(HeaderSecretValue);
    [Fact] void should_use_the_global_secret_when_nothing_narrower_exists() => _globalOnlyForOthers.ShouldEqual("the-global-value");
}
