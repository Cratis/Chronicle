// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites.given;

/// <summary>
/// Another replay is promoted into the read model at a given moment of an exactly-once write.
/// </summary>
/// <param name="fixture">The shared <see cref="ReplicaSetMongoDBFixture"/>.</param>
public abstract class a_promotion_during_a_write(ReplicaSetMongoDBFixture fixture) : a_counter_written_by_several_partitions(fixture)
{
    const string Previous = "previous";
    const string Replacement = "replacement";

    protected BsonValue? _primary;
    protected BsonValue? _positionCollection;
    protected int? _written;
    protected int? _movedAside;

    protected abstract bool IsTheMoment(CommandStartedEvent command);

    /// <summary>
    /// Writes an event while the other collection is promoted at the moment the specification picks.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task WriteWhileAReplayIsPromoted()
    {
        await Increment("issue-1", 5);
        await _otherDatabase.GetCollection<BsonDocument>(Replacement).InsertOneAsync(new BsonDocument { { "_id", CounterId }, { "count", 100 } });
        Interrupt(IsTheMoment, () =>
        {
            _otherDatabase.RenameCollection(Container, Previous);
            _otherDatabase.RenameCollection(Replacement, Container);
        });

        await Increment("issue-1", 10);

        _primary = await UuidOf(Container);
        _positionCollection = await CollectionOfPosition(10);
        _written = await CountIn(Container);
        _movedAside = await CountIn(Previous);
    }
}
