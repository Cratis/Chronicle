// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

public class and_a_server_error_occurs : for_Sink.given.a_sink_choosing_its_time_mode
{
    readonly MongoCommandException _failure = new(
        new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017))),
        "private row key",
        new BsonDocument(),
        new BsonDocument("code", 91));

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        _failure.AddErrorLabel("RetryableWriteError");
        _primary.UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<UpdateResult>(_failure));
        _primary.FindOneAndUpdateAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<FindOneAndUpdateOptions<BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<BsonDocument>(_failure));
    }

    [Theory]
    [InlineData(SinkWriteMode.Always, true)]
    [InlineData(SinkWriteMode.GuardedUpsert, false)]
    public async Task should_wrap_only_the_claimed_command_and_keep_its_retry_decision(SinkWriteMode mode, bool claimed)
    {
        var claim = new SinkWriteClaim(new("thing", "events"), "partition", 1, null, SinkClaimedWrite.Main);
        var error = await Catch.Exception(() => _sink.ApplyChangesWithClaim(_firstKey, Changes(1), 1, mode, claim));

        ReferenceEquals(error, _failure).ShouldEqual(!claimed);
        new MongoDBStorageErrorClassifier().IsTransient(error).ShouldBeTrue();
        if (claimed)
        {
            error.Message.ShouldNotContain(_failure.Message);
        }
    }
}
