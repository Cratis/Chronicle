// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

[Collection(MongoDBCollection.Name)]
public class and_another_owner_still_has_an_open_event(MongoDBFixture fixture) : given.a_mongo_sink_with_partition_retries(fixture)
{
    const string Schema = """
        {"type":"object","properties":{"id":{"type":"string"},"total":{"type":"integer","format":"int32"}}}
        """;

    static readonly Key _first = new("first", ArrayIndexers.NoIndexers);
    static readonly Key _second = new("second", ArrayIndexers.NoIndexers);

    Exception _rejection;
    FailedPartition? _firstFailure;
    int _storedTotal;

    async Task Establish()
    {
        await CreateSink(ReadModelObserverType.Projection, Schema);
        await Sink.ApplyChanges(_first, Changes(1), 1UL);
        await ValidateWith(new BsonDocument("total", new BsonDocument("$ne", -1)));
    }

    async Task Because()
    {
        await Sink.BeginBulk();
        using var first = (await Sink.BeginEvent("first-owner", _first, 2UL, sharesDocuments: true))!;
        await Sink.EndBulk();
        await Sink.BeginBulk();
        using (var second = (await Sink.BeginEvent("second-owner", _second, 3UL, sharesDocuments: true))!)
        {
            _rejection = await Catch.Exception(() => Sink.ApplyChangesFor(second, _second, Changes(-1), 3UL, SinkWriteMode.Always, immediately: false));
        }

        await Sink.ApplyChangesFor(first, _first, Changes(2), 2UL, SinkWriteMode.Always, immediately: false);
        _firstFailure = first.End();
        _storedTotal = (await Document("first"))["total"].AsInt32;
    }

    [Fact] void should_receive_the_second_owners_rejection_without_flushing() => _rejection.ShouldBeOfExactType<MongoWriteException>();
    [Fact] void should_not_refuse_the_first_owners_open_event() => _firstFailure.ShouldBeNull();
    [Fact] void should_keep_the_first_owners_write() => _storedTotal.ShouldEqual(2);

    static Changeset<AppendedEvent, ExpandoObject> Changes(int total)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["total"] = total;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.ReplaceState(state, [new PropertyDifference("total", null, total)]);
        return changeset;
    }
}
