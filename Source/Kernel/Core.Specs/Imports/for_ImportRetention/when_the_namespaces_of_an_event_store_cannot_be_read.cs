// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

public class when_the_namespaces_of_an_event_store_cannot_be_read : given.an_import_retention
{
    ImportId _inTheNextEventStore;
    Exception _error;

    async Task Establish()
    {
        const string Unreadable = "unreadable";
        var namespaces = Substitute.For<INamespaceStorage>();
        namespaces.GetAll().Returns(Task.FromException<IEnumerable<NamespaceState>>(new TimeoutException()));
        var unreadable = Substitute.For<IEventStoreStorage>();
        unreadable.Namespaces.Returns(namespaces);
        _storage.GetEventStore(Unreadable).Returns(unreadable);
        _storage.GetEventStores().Returns([(EventStoreName)Unreadable, (EventStoreName)EventStore]);
        _inTheNextEventStore = await Import(ImportState.Staging, LongAgo);
    }

    async Task Because() => _error = await Catch.Exception(_retention.Sweep);

    [Fact] void should_not_fail_the_sweep() => _error.ShouldBeNull();
    [Fact] async Task should_sweep_the_next_event_store() => await _grains[_inTheNextEventStore].Received(1).AbandonIfExpired();
}
