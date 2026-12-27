// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.given;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// A sink that chooses its time mode from what a substituted database says the container holds.
/// </summary>
public class a_sink_choosing_its_time_mode : sink_collections_over_a_substituted_database
{
    protected Sink _sink;
    protected RecordingLogger _logger = new();
    protected IMongoCollection<BsonDocument> _primary;
    protected readonly List<(WriteModel<BsonDocument>[] Operations, BulkWriteOptions? Options)> _batches = [];
    protected readonly Key _firstKey = new("first", ArrayIndexers.NoIndexers);
    protected readonly Key _secondKey = new("second", ArrayIndexers.NoIndexers);
    internal SinkTimeModes _modes;

    /// <summary>Gets whether the fixture should invalidate its known format after a refusal, as the factory does.</summary>
    protected virtual bool ObserveRefusals => false;

    /// <summary>Gets the kind of observer that writes the read model.</summary>
    protected virtual ReadModelObserverType ObserverType => ReadModelObserverType.Projection;

    void Establish()
    {
        var readModel = new ReadModelDefinition(
            "thing",
            Primary,
            "Thing",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ObserverType,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, JsonSchema.FromType<Model>() } },
            [new IndexDefinition((PropertyPath)"count")]);
        _primary = _database.GetCollection<BsonDocument>(Primary);
        _primary.Database.Returns(_database);
        _primary.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var operations = call.ArgAt<IEnumerable<WriteModel<BsonDocument>>>(0).ToArray();
                _batches.Add((operations, call.ArgAt<BulkWriteOptions>(1)));
                return Task.FromResult<BulkWriteResult<BsonDocument>>(new BulkWriteResult<BsonDocument>.Acknowledged(operations.Length, 0, 0, 0, 0, operations, []));
            });

        SinkTimeMode ModeFor(TimeOfDayFormat format)
        {
            var formats = new TypeFormats();
            var expando = new ExpandoObjectConverter(formats, format);
            var converter = new MongoDBConverter(expando, formats, readModel, NullLogger<MongoDBConverter>.Instance, format);
            ISinkWrites writes = format == TimeOfDayFormat.Text ? new TextTimeSinkWrites() : UnfencedSinkWrites.Instance;
            if (ObserveRefusals)
            {
                writes = new RefusalObservingSinkWrites(writes, _ => _collections.ForgetFormat());
            }
            var changesets = new ChangesetConverter(readModel, converter, _collections, expando, NullLogger<ChangesetConverter>.Instance, writes);
            return new(converter, expando, changesets, writes);
        }

        _modes = new(ModeFor(TimeOfDayFormat.Date), () => ModeFor(TimeOfDayFormat.Text), _collections);
        var requested = _modes.Requested;
        _sink = new Sink(
            readModel,
            requested.Converter,
            _collections,
            requested.ChangesetConverter,
            requested.ExpandoObjectConverter,
            Substitute.For<IReadModelChangeStreams>(),
            _logger,
            requested.Writes,
            Substitute.For<IStorageAuthorizationDiagnostics>())
        {
            TimeModes = _modes
        };
    }

    protected void ContainerBecomesText()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        _modes.Forget();
    }

    protected static Changeset<AppendedEvent, ExpandoObject> Changes(int count)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.ReplaceState(state, [new PropertyDifference("count", null, count)]);
        return changeset;
    }

    record Model(string Id, int Count);
}
