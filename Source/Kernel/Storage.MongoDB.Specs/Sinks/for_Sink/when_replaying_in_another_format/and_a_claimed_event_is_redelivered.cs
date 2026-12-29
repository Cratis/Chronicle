// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format;

public class and_a_claimed_event_is_redelivered : given.a_replay_that_holds_times_as_text
{
    readonly SinkWriteClaim _claim = new(new("thing", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly RenderArgs<BsonDocument> _render = new(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry);
    BsonDocument? _row;
    SinkClaimResult _first;
    SinkClaimResult _redelivery;

    void Establish()
    {
        _shadow.WithReadPreference(ReadPreference.Primary).Returns(_shadow);
        _shadow.FindOneAndUpdateAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<FindOneAndUpdateOptions<BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var options = call.Arg<FindOneAndUpdateOptions<BsonDocument>>();
                var filter = call.Arg<FilterDefinition<BsonDocument>>().Render(_render);
                options.Hint.ShouldEqual(new BsonString(TextTimeContainer.IndexName));
                options.BypassDocumentValidation.ShouldEqual(true);
                filter["_id"]["opens"].BsonType.ShouldEqual(BsonType.String);
                var values = call.Arg<UpdateDefinition<BsonDocument>>().Render(_render).AsBsonDocument;
                var token = values["$addToSet"][WellKnownProperties.Claims];
                filter[WellKnownProperties.Claims]["$ne"].ShouldEqual(token);
                if (_row is not null)
                {
                    return Task.FromResult<BsonDocument>(null!);
                }

                var tokens = new BsonArray { token };
                _row = new BsonDocument { { WellKnownProperties.Claims, tokens }, { "count", values["$set"]["count"] } };
                return Task.FromResult(new BsonDocument(WellKnownProperties.Claims, tokens));
            });
        _shadow.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var filter = call.Arg<FilterDefinition<BsonDocument>>().Render(_render);
                filter["_id"]["opens"].BsonType.ShouldEqual(BsonType.String);
                var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
                cursor.Current.Returns(new[] { _row! });
                cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
                return Task.FromResult(cursor);
            });
    }

    async Task Because()
    {
        _first = await _sink.ApplyChangesWithClaim(_timeKey, Changes(1), 1, SinkWriteMode.Always, _claim);
        _redelivery = await _sink.ApplyChangesWithClaim(_timeKey, Changes(2), 1, SinkWriteMode.OnlyWhenAdvancingWatermark, _claim);
    }

    [Fact] void should_store_the_claim_in_the_text_shadow() => _first.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
    [Fact] void should_recognize_the_claim_in_the_text_shadow() => _redelivery.Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    [Fact] void should_keep_the_original_value() => _row!["count"].ToInt32().ShouldEqual(1);
}
