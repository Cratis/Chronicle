// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Net;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

public class and_a_reducer_write_covering_several_events_is_refused : for_Sink.given.a_sink_choosing_its_time_mode
{
    const int DocumentValidationFailure = 121;

    static readonly EventSequenceNumber _firstEvent = 3UL;
    static readonly EventSequenceNumber _lastEvent = 7UL;

    SinkClaimResult _result;

    protected override ReadModelObserverType ObserverType => ReadModelObserverType.Reducer;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        var refusal = new MongoCommandException(
            new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017))),
            "refused",
            new BsonDocument(),
            new BsonDocument("code", DocumentValidationFailure));
        _primary.FindOneAndUpdateAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<FindOneAndUpdateOptions<BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<BsonDocument>(refusal));
    }

    async Task Because()
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = 5;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), AppendedEvent.EmptyWithEventSequenceNumber(_firstEvent), new ExpandoObject());
        changeset.ReplaceState(state, [new PropertyDifference("count", null, 5)]);
        var claim = new SinkWriteClaim(new("thing", "events"), "partition", _lastEvent, null, SinkClaimedWrite.Main);
        _result = await _sink.ApplyChangesWithClaim(_firstKey, changeset, _lastEvent, SinkWriteMode.Always, claim);
    }

    [Fact] void should_report_the_first_event_as_where_the_retry_starts() => _result.WriteResult.FailedPartitions.Single().EventSequenceNumber.ShouldEqual(_firstEvent);
    [Fact] void should_not_store_the_claim() => _result.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
}
