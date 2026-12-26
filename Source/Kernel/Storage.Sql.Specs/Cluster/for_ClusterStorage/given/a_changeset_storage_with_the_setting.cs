// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.given;

public abstract class a_changeset_storage_with_the_setting : Specification
{
    protected class DatabaseWasUsed : Exception;

    protected IDatabase _database;
    protected IChangesetStorage _changesets;
    protected IChangeset<AppendedEvent, ExpandoObject> _changeset;
    protected Exception _error;
    ServiceProvider _services;

    protected abstract bool StoresChangesets { get; }

    void Establish()
    {
        _database = Substitute.For<IDatabase>();
        _database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(Task.FromException<DbContextScope<NamespaceDbContext>>(new DatabaseWasUsed()));
        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.Changes.Returns([]);

        // Built by the container, as in the server, so the setting has to arrive through the constructor the server uses.
        _services = new ServiceCollection()
            .AddSingleton(_database)
            .AddSingleton(Substitute.For<IInstancesOf<ISinkFactory>>())
            .AddSingleton(Substitute.For<Choreography.Storage.IJobsStorage>())
            .AddSingleton(new JsonSerializerOptions())
            .AddSingleton(Substitute.For<Json.IExpandoObjectConverter>())
            .AddSingleton(Options.Create(new ChronicleOptions { Features = new() { ChangesetStorage = StoresChangesets } }))
            .AddSingleton<IClusterStorage, ClusterStorage>()
            .BuildServiceProvider();
        _changesets = _services.GetRequiredService<IClusterStorage>()
            .CreateStorageForEventStore("orders", null!)
            .GetNamespace(EventStoreNamespaceName.Default)
            .Changesets;
    }

    void Destroy() => _services.Dispose();
}
