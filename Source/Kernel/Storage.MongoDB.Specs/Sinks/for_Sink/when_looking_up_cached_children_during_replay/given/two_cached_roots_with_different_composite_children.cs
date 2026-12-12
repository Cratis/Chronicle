// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay.given;

public class two_cached_roots_with_different_composite_children : a_sink_with_indexes
{
    async Task Establish()
    {
        _converter.ToBsonValue(Arg.Any<Key>()).Returns(call => new BsonString((string)call.Arg<Key>().Value));
        _changesetConverter.ToUpdateDefinition(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>())
            .Returns(new UpdateDefinitionAndArrayFilters(new BsonDocument("$set", new BsonDocument("pending", true)), [], true));
        _collection.FindAsync(
            Arg.Any<FilterDefinition<BsonDocument>>(),
            Arg.Any<FindOptions<BsonDocument, BsonDocument>>(),
            Arg.Any<CancellationToken>()).Returns(Substitute.For<IAsyncCursor<BsonDocument>>());

        await _sink.BeginReplay(new ReplayContext(
            new ReadModelType(_readModel.Identifier, ReadModelGeneration.First),
            _readModel.ContainerName,
            "revert",
            DateTimeOffset.UtcNow));
        await Cache("first", 1);
        await Cache("second", 2);
    }

    void Destroy() => _sink.Dispose();

    protected static Key Root(string id) => new(id, ArrayIndexers.NoIndexers);

    protected static ExpandoObject ChildKey(int number) => new { region = "north", number }.AsExpandoObject();

    async Task Cache(string root, int number)
    {
        var state = new { children = new[] { new { childId = new { region = "north", number } } } }.AsExpandoObject();
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.CurrentState.Returns(state);
        changeset.Changes.Returns([]);
        await _sink.ApplyChanges(Root(root), changeset, EventSequenceNumber.First);
    }
}
