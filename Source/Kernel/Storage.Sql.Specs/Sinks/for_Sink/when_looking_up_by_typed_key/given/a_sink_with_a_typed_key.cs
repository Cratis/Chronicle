// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

[PerFactSpecificationLifecycle] // Facts run their own asynchronous operations, so each fact gets its own context.
public abstract class a_sink_with_a_typed_key<THarness> : Specification
    where THarness : ISqlSinkHarness, new()
{
    const string ContainerName = "typed_keys";

    protected THarness _harness;
    protected ISink _sink;
    ReadModelDefinition _definition;

    protected virtual THarness CreateHarness() => new();

    protected void Arrange(string schemaOfKey)
    {
        var schema = JsonSchema.FromJson(
            $$"""
            {
              "type": "object",
              "properties": {
                "id": {{schemaOfKey}},
                "count": { "type": "integer", "format": "int32" }
              }
            }
            """);
        _definition = new ReadModelDefinition(
            "typed-key",
            ContainerName,
            "Typed key",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "typed-key-projection",
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        _harness = CreateHarness();
        _sink = _harness.CreateSink(_definition);
    }

    protected static Key KeyFor(object value) => new(value, ArrayIndexers.NoIndexers);

    protected async Task Write(object key, int count, ulong sequence = 1, SinkWriteMode mode = SinkWriteMode.Always)
    {
        var changeset = ChangesetFor(TypedKeys.TextOf(key), sequence);
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count;
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("count"), null, count)])]);
        var result = await _sink.ApplyChangesWithResult(KeyFor(key), changeset, sequence, mode);
        result.FailedPartitions.ShouldBeEmpty();
        result.IsSuperseded.ShouldBeFalse();
    }

    protected async Task Remove(object key, ulong sequence = 2, SinkWriteMode mode = SinkWriteMode.Always)
    {
        var changeset = ChangesetFor(TypedKeys.TextOf(key), sequence);
        changeset.HasBeenRemoved().Returns(true);
        changeset.Changes.Returns([]);
        await _sink.ApplyChanges(KeyFor(key), changeset, sequence, mode);
    }

    protected async Task<int?> Count(object key) => CountOf(await _sink.FindOrDefault(KeyFor(key)));

    protected async Task<int?> PrimaryCount(object key) => CountOf(await _sink.FindInPrimaryOrDefault(KeyFor(key)));

    protected async Task<int> Rows()
    {
        await using var context = OpenInspectionContext();
        return await context.Entries.CountAsync();
    }

    protected ReplayContext ReplayContext() => new(
        new ReadModelType("typed-key", ReadModelGeneration.First),
        ContainerName,
        $"{ContainerName}-revert",
        DateTimeOffset.UtcNow);

    protected ReadModelDbContext OpenInspectionContext()
    {
        var connection = _harness.ConnectionString;
        var builder = new DbContextOptionsBuilder<ReadModelDbContext>();
        if (connection.GetDatabaseType() == DatabaseType.PostgreSql)
        {
            builder = new(SpecDbContextOptions.Kernel<ReadModelDbContext>(connection));
        }
        else
        {
            builder.UseDatabaseFromConnectionString(connection);
            builder.AddConceptAsSupport().WithoutServiceProviderCaching();
        }

        return new ReadModelDbContext(
            builder.Options,
            ContainerName,
            ProjectedColumns.ForSchema(_definition.GetSchemaForLatestGeneration()),
            Substitute.For<IReadModelMigrator>());
    }

    static IChangeset<AppendedEvent, ExpandoObject> ChangesetFor(string eventSourceId, ulong sequence)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Incoming.Returns(new AppendedEvent(EventContext.Empty with { EventSourceId = eventSourceId, SequenceNumber = sequence }, new ExpandoObject()));
        return changeset;
    }

    static int? CountOf(ExpandoObject? instance) =>
        instance is null ? null : Convert.ToInt32(((IDictionary<string, object?>)instance)["count"], CultureInfo.InvariantCulture);

    void Destroy() => _harness?.Dispose();
}
