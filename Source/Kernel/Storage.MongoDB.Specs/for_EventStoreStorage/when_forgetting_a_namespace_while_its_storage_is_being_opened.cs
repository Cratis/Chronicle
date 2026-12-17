// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage;

public class when_forgetting_a_namespace_while_its_storage_is_being_opened : given.an_event_store_storage
{
    static readonly EventStoreNamespaceName _namespace = "tenant";
    bool _openerArrived;
    IEventStoreNamespaceStorage _opened;
    IEventStoreNamespaceStorage _later;

    void Establish() => _eventStoreDatabase.RendezvousOnGetNamespaceDatabase = true;

    async Task Because()
    {
        var opening = Task.Run(() => _storage.GetNamespace(_namespace));
        _openerArrived = _eventStoreDatabase.WaitForFirstCaller();
        await _storage.ForgetNamespace(_namespace);
        _eventStoreDatabase.ReleaseCallers();
        _opened = await opening;
        _later = _storage.GetNamespace(_namespace);
    }

    [Fact] void should_have_forgotten_while_the_opener_held_the_old_handle() => _openerArrived.ShouldBeTrue();
    [Fact] void should_open_a_fresh_database_handle_after_the_forget() => _eventStoreDatabase.NamespaceDatabaseCalls.ShouldEqual(2);
    [Fact] void should_cache_the_storage_built_from_the_fresh_handle() => _later.ShouldBeSame(_opened);
}
