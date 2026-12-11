// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.for_Database.given;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceStorage;

public class when_a_listed_namespace_begins_closing : a_sqlite_database
{
    const string Store = "lifecycle-store";
    const string Name = "closing-namespace";
    NamespaceStorage _names;
    NamespaceLifecycleStorage _lifecycles;
    NamespaceLifecycle _open;
    IEnumerable<NamespaceState> _observed;
    bool _stillListed;

    async Task Establish()
    {
        _lifecycles = new(() => _database.EventStore(Store));
        _names = new(Store, _database, _lifecycles);
        var now = DateTimeOffset.UtcNow;
        await _names.Create(Name, now);
        _open = NamespaceLifecycle.Open(Name, NamespaceIncarnationId.New(), now);
        (await _lifecycles.TryWrite(Name, null, _open)).ShouldBeTrue();
    }

    async Task Because()
    {
        using var deadline = new CancellationTokenSource(Deadline);
        var snapshots = _names.ObserveAll().Publish();
        var initial = snapshots.FirstAsync().ToTask(deadline.Token);
        var updated = snapshots.Skip(1).FirstAsync().ToTask(deadline.Token);
        using var subscription = snapshots.Connect();
        (await initial).Select(_ => _.Name.Value).ShouldEqual([Name]);

        var closing = _open.BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow);
        (await _lifecycles.TryWrite(Name, _open.Revision, closing)).ShouldBeTrue();
        _observed = await updated;
        _stillListed = await _names.IsListed(Name);
    }

    [Fact]
    void should_stop_publishing_the_namespace_before_its_listing_is_deleted()
    {
        _observed.ShouldBeEmpty();
        _stillListed.ShouldBeTrue();
    }
}
