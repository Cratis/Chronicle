// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format;

public class and_the_read_model_is_read : given.a_replay_that_holds_times_as_text
{
    readonly List<string> _filters = [];

    void Establish() => _primary
        .FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
        .Returns(call =>
        {
            _filters.Add(call.Arg<FilterDefinition<BsonDocument>>().Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).ToJson());
            var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
            cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);
            return Task.FromResult(cursor);
        });

    async Task Because()
    {
        await _sink.GetLastHandledPosition(_timeKey);
        await _sink.FindInPrimaryOrDefault(_timeKey);
        await _sink.FindByCompositeKey(_timeKey);
    }

    [Fact] void should_look_up_the_last_handled_position_by_a_date() => _filters[0].ShouldContain("ISODate");
    [Fact] void should_look_up_the_instance_by_a_date() => _filters[1].ShouldContain("ISODate");
    [Fact] void should_look_up_the_composite_key_by_a_date() => _filters[2].ShouldContain("ISODate");
}
