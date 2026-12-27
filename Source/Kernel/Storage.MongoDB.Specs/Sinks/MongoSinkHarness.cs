// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Runs the shared <see cref="ISink"/> contract against the MongoDB sink, in a database of its own.
/// </summary>
/// <remarks>
/// The fixture is a property rather than a constructor argument because the contract creates the harness
/// itself; a case needing the container overrides that and hands one over.
/// </remarks>
public class MongoSinkHarness : ISinkHarness
{
    IMongoClient? _client;
    string? _databaseName;

    /// <summary>
    /// Gets the <see cref="IMongoDatabase"/> the sink was created in, for a case that needs to reach past the sink.
    /// </summary>
    public IMongoDatabase Database { get; private set; } = default!;

    /// <summary>
    /// Gets or sets the <see cref="MongoDBFixture"/> supplying the container.
    /// </summary>
    public MongoDBFixture? Fixture { get; set; }

    /// <summary>
    /// Gets or sets the connection string to use instead of the <see cref="Fixture"/>.
    /// </summary>
    /// <remarks>
    /// Observing instances needs a change stream, which only a replica set serves; a case observing instances
    /// points the harness at a replica-set container through this.
    /// </remarks>
    public string? ConnectionString { get; set; }

    /// <summary>Gets or sets the callback observing commands sent to the server.</summary>
    public Action<CommandStartedEvent>? CommandStarted { get; set; }

    /// <summary>Gets or sets the callback observing commands the server failed.</summary>
    public Action<CommandFailedEvent>? CommandFailed { get; set; }

    /// <summary>Gets or sets a hook wrapping writes for deterministic server-rejection scenarios.</summary>
    public Func<ISinkWrites, ISinkWrites>? WrapWrites { get; set; }

    /// <inheritdoc/>
    public ISink CreateSink(ReadModelDefinition definition)
    {
        _databaseName = MongoDBSpecDatabaseNames.New();
        var settings = MongoClientSettings.FromConnectionString(ConnectionString ?? Fixture!.ConnectionString);
        settings.ClusterConfigurator = cluster =>
        {
            if (CommandStarted is { } started)
            {
                cluster.Subscribe(started);
            }
            if (CommandFailed is { } failed)
            {
                cluster.Subscribe(failed);
            }
        };
        _client = new MongoClient(settings);
        var database = _client.GetDatabase(_databaseName);
        Database = database;

        var typeFormats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        var collections = new SinkCollections(definition, database);
        var mongoDBConverter = new MongoDBConverter(expandoObjectConverter, typeFormats, definition, NullLogger<MongoDBConverter>.Instance);
        var writes = WrapWrites?.Invoke(UnfencedSinkWrites.Instance) ?? UnfencedSinkWrites.Instance;
        var changesetConverter = new ChangesetConverter(definition, mongoDBConverter, collections, expandoObjectConverter, NullLogger<ChangesetConverter>.Instance, writes);

        var changeStreams = new ReadModelChangeStreams(NullLogger<ReadModelChangeStreams>.Instance);

        return new Sink(definition, mongoDBConverter, collections, changesetConverter, expandoObjectConverter, changeStreams, NullLogger<Sink>.Instance, writes);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_client is not null && _databaseName is not null)
        {
            _client.DropDatabase(_databaseName);
            _client.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
