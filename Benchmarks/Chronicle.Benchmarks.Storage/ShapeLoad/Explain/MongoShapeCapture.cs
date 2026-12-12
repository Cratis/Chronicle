// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Records the first matching command in a scoped MongoDB read.</summary>
internal sealed class MongoShapeCapture
{
    static readonly string[] _envelope = ["$db", "$clusterTime", "$readPreference", "lsid", "txnNumber", "autocommit", "startTransaction", "readConcern"];
    readonly AsyncLocal<Observation?> _current = new();

    /// <summary>Issues a read while observing commands to the expected fixture collection.</summary>
    /// <param name="database">Expected fixture database.</param>
    /// <param name="collection">Expected fixture collection.</param>
    /// <param name="issue">The storage call.</param>
    /// <returns>The first matching read, if issued.</returns>
    internal async Task<MongoShape?> Observe(string database, string collection, Func<Task> issue)
    {
        var previous = _current.Value;
        var observation = new Observation(database, collection);
        _current.Value = observation;
        try
        {
            await issue();
            return observation.Shape;
        }
        finally
        {
            _current.Value = previous;
        }
    }

    /// <summary>Observes a driver command inside the current scope.</summary>
    /// <param name="command">The command event.</param>
    internal void Record(CommandStartedEvent command)
    {
        var observation = _current.Value;
        if (observation is null || observation.Shape is not null || command.CommandName is not ("find" or "aggregate" or "count") ||
            command.DatabaseNamespace.DatabaseName != observation.Database || command.Command[command.CommandName] != observation.Collection)
        {
            return;
        }

        // The driver can supply an immutable RawBsonDocument owned by the command event.
        var query = BsonSerializer.Deserialize<BsonDocument>(command.Command.ToBson());
        foreach (var field in _envelope) query.Remove(field);
        observation.Shape = new(query);
    }

    sealed record Observation(string Database, string Collection)
    {
        internal MongoShape? Shape { get; set; }
    }
}
