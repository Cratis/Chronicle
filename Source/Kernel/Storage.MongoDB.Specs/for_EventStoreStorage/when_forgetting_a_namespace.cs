// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage;

public class when_forgetting_a_namespace : given.an_event_store_storage
{
    static readonly EventStoreNamespaceName _namespace = "tenant";
    IEventStoreNamespaceStorage _cached;
    IEventStoreNamespaceStorage _next;
    bool _dataRemains;

    void Establish() => _cached = _storage.GetNamespace(_namespace);

    async Task Because()
    {
        await _storage.ForgetNamespace(_namespace);
        _dataRemains = await _storage.NamespaceDataRemains(_namespace);
        _next = _storage.GetNamespace(_namespace);
    }

    [Fact] void should_return_fresh_namespace_storage() => ReferenceEquals(_next, _cached).ShouldBeFalse();
    [Fact] void should_leave_namespace_data_in_place() => _dataRemains.ShouldBeTrue();
}
