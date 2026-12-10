// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.for_Database.given;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceStorage;

public class when_a_listing_contains_retiring_or_retired_names : a_sqlite_database
{
    const string Store = "lifecycle-store";
    NamespaceStorage _names;
    IEnumerable<NamespaceState> _snapshot;
    IEnumerable<NamespaceState> _observed;

    async Task Establish()
    {
        var lifecycles = new NamespaceLifecycleStorage(() => _database.EventStore(Store));
        _names = new(Store, _database, lifecycles);
        var now = DateTimeOffset.UtcNow;
        await _names.Create("legacy", now);
        foreach (var status in Enum.GetValues<NamespaceLifecycleStatus>())
        {
            EventStoreNamespaceName name = status.ToString();
            await _names.Create(name, now);
            var lifecycle = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), now) with { Status = status };
            (await lifecycles.TryWrite(name, null, lifecycle)).ShouldBeTrue();
        }
    }

    async Task Because()
    {
        _snapshot = await _names.GetAll();
        using var deadline = new CancellationTokenSource(Deadline, TimeProvider.System);
        _observed = await _names.ObserveAll().FirstAsync().ToTask(deadline.Token);
    }

    [Fact] void should_only_list_admitted_names() => _snapshot.Select(_ => _.Name.Value).Order(StringComparer.Ordinal).ShouldEqual(["Open", "Preparing", "legacy"]);
    [Fact] void should_only_publish_admitted_names() => _observed.Select(_ => _.Name.Value).Order(StringComparer.Ordinal).ShouldEqual(["Open", "Preparing", "legacy"]);
}
