// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Changesets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.given;

public abstract class a_changeset_storage_with_the_setting : Specification
{
    protected const string Replayed = "orders";
    protected const string Other = "customers";

    protected IChangesetStorage _changesets;
    protected IChangeset<AppendedEvent, ExpandoObject> _changeset;
    protected Exception _error;
    readonly string _path = Path.Combine(Path.GetTempPath(), $"chronicle-changesets-{Guid.NewGuid():N}.db");
    ServiceProvider _services;

    protected abstract bool StoresChangesets { get; }

    async Task Establish()
    {
        await using (var context = Context())
        {
            await context.Database.MigrateAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(Context(), () => { })));
        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.Changes.Returns([]);

        // Built by the container, as in the server, so the setting has to arrive through the constructor the server uses.
        _services = new ServiceCollection()
            .AddSingleton(database)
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

    void Destroy()
    {
        _services.Dispose();
        File.Delete(_path);
    }

    protected Task Save(ReadModelContainerName readModel) => _changesets.Save(
        readModel,
        new Key("1", ArrayIndexers.NoIndexers),
        new EventType("order-placed", EventTypeGeneration.First),
        EventSequenceNumber.First,
        CorrelationId.New(),
        _changeset);

    protected async Task StoreDirectly(params string[] readModels)
    {
        await using var context = Context();
        context.Changesets.AddRange(readModels.Select(readModel => new Changeset { Id = Guid.NewGuid().ToString(), ReadModelName = readModel, ChangesetData = "{}" }));
        await context.SaveChangesAsync();
    }

    protected async Task<string[]> ReadModelsWithStoredChangesets()
    {
        await using var context = Context();
        return await context.Changesets.Select(changeset => changeset.ReadModelName).ToArrayAsync();
    }

    NamespaceDbContext Context() =>
        new(new DbContextOptionsBuilder<NamespaceDbContext>()
            .AddConceptAsSupport()
            .WithoutServiceProviderCaching()
            .UseSqlite($"DataSource={_path};Pooling=False;Default Timeout=30")
            .Options);
}
