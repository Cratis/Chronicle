// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class while_a_write_that_fails_is_sent : given.a_sink_choosing_its_time_mode
{
    Key _timeKey;
    int _writes;
    int _reads;
    FailedPartition[] _failures = [];

    void Establish()
    {
        // Only a key holding a time of day is kept under a different name in each format.
        var parts = new ExpandoObject();
        ((IDictionary<string, object?>)parts)["opens"] = new TimeOnly(8, 30);
        _timeKey = new FlatCompositeKey(parts, ArrayIndexers.NoIndexers);

        Holds(Primary, TimeOfDayFormat.Text);
        _primary.UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => Write());
        _primary.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _reads++;
                return Task.FromResult(Substitute.For<IAsyncCursor<BsonDocument>>());
            });
    }

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChangesImmediately(_timeKey, Changes(1), 1UL, SinkWriteMode.Always);
        _failures = (await _sink.ApplyChangesImmediately(_timeKey, Changes(2), 2UL, SinkWriteMode.Always)).ToArray();
        await _sink.FindOrDefault(_timeKey);
    }

    [Fact] void should_report_the_failed_write() => _failures.Length.ShouldEqual(1);
    [Fact] void should_ask_the_server_for_the_instance_again() => _reads.ShouldEqual(1);

    Task<UpdateResult> Write()
    {
        if (++_writes == 1) return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));

        // Another operation learns that the container was replaced, so the format is not known when this write fails.
        _modes.Forget();
        return Task.FromException<UpdateResult>(server_errors.Write(server_errors.BadValue));
    }
}
