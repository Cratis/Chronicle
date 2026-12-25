// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_projection_stores_a_changeset.given;

public class a_cluster_storage_with_the_setting : Specification
{
    protected class DatabaseWasUsed : Exception;

    protected IDatabase _database;
    protected Exception _error;

    protected async Task StoreWithChangesetStorage(bool enabled)
    {
        _database = Substitute.For<IDatabase>();
        _database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(Task.FromException<DbContextScope<NamespaceDbContext>>(new DatabaseWasUsed()));

        // Built by the container, as in the server, so the setting has to arrive through the constructor the server uses.
        await using var services = new ServiceCollection()
            .AddSingleton(_database)
            .AddSingleton(Substitute.For<IInstancesOf<ISinkFactory>>())
            .AddSingleton(Substitute.For<Choreography.Storage.IJobsStorage>())
            .AddSingleton(new JsonSerializerOptions())
            .AddSingleton(Substitute.For<Json.IExpandoObjectConverter>())
            .AddSingleton(Options.Create(new ChronicleOptions { Features = new() { ChangesetStorage = enabled } }))
            .AddSingleton<IClusterStorage, ClusterStorage>()
            .BuildServiceProvider();
        var storage = services.GetRequiredService<IClusterStorage>()
            .CreateStorageForEventStore("orders", null!)
            .GetNamespace(EventStoreNamespaceName.Default);
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Changes.Returns([]);

        _error = await Catch.Exception(() => storage.Changesets.Save(
            "orders",
            new Key("1", ArrayIndexers.NoIndexers),
            new EventType("order-placed", EventTypeGeneration.First),
            EventSequenceNumber.First,
            CorrelationId.New(),
            changeset));
    }
}
