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

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_a_claimed_write_from_the_previous_format_is_refused : given.a_sink_choosing_its_time_mode
{
    const string ProviderDetail = "provider detail with a row key";

    Exception _ordinaryError;
    Exception _claimError;

    protected override bool ObserveRefusals => true;

    void Establish()
    {
        _primary.UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<UpdateResult>(Rejected("update")));
        _primary.FindOneAndUpdateAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<FindOneAndUpdateOptions<BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<BsonDocument>(Rejected("findAndModify")));
    }

    async Task Because()
    {
        await ReplaceContainerBehindTheSink();
        _ordinaryError = await Catch.Exception(() => _sink.ApplyChangesWithResult(_firstKey, Changes(1), 1, SinkWriteMode.Always));
        await ReplaceContainerBehindTheSink();
        var claim = new SinkWriteClaim(new("thing", "events"), "partition", 2, null, SinkClaimedWrite.Main);
        _claimError = await Catch.Exception(() => _sink.ApplyChangesWithClaim(_secondKey, Changes(2), 2, SinkWriteMode.Always, claim));
        await _modes.Capture();
    }

    [Fact] void should_report_a_format_refusal_as_for_an_ordinary_write()
    {
        TimeFormatRefusal.IsRefusal(_ordinaryError).ShouldBeTrue();
        TimeFormatRefusal.IsRefusal(_claimError).ShouldBeTrue();
        _claimError.ShouldBeOfExactType<MongoCommandException>();
    }

    [Fact] void should_not_expose_the_provider_detail() => _claimError.Message.ShouldNotContain(ProviderDetail);
    [Fact] void should_refresh_the_time_format_after_refusal() => _sink.KeepsTimeOfDayAsText.ShouldBeTrue();

    [Fact] Task should_not_fall_back_to_an_ordinary_write() =>
        _primary.Received(1).UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>());

    static MongoCommandException Rejected(string command) => new(
        new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017))),
        ProviderDetail,
        new BsonDocument(command, Primary),
        new BsonDocument { { "ok", 0 }, { "code", 121 }, { "errmsg", ProviderDetail } });

    async Task ReplaceContainerBehindTheSink()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        await _modes.Capture();
        Holds(Primary, TimeOfDayFormat.Text);
    }
}
