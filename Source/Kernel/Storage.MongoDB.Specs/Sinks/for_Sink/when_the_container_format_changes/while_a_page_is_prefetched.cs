// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class while_a_page_is_prefetched : given.a_sink_choosing_its_time_mode
{
    readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _reads;
    int _readsAfterwards;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        _primary.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Read());
    }

    async Task Because()
    {
        await _sink.BeginBulk();
        var prefetch = _sink.PrefetchPage([_firstKey, _secondKey]);
        await _reading.Task;

        // Another operation finds the new container and moves what the window holds on to its format.
        ContainerBecomesText();
        await _sink.ApplyChanges(new Key("third", ArrayIndexers.NoIndexers), Changes(1), 1UL);
        _release.SetResult();
        await prefetch;

        var before = _reads;
        await _sink.FindOrDefault(_firstKey);
        await _sink.FindOrDefault(_secondKey);
        _readsAfterwards = _reads - before;
    }

    [Fact] void should_ask_the_server_for_the_found_and_the_missing_instance_again() => _readsAfterwards.ShouldEqual(2);

    async Task<IAsyncCursor<BsonDocument>> Read()
    {
        _reads++;
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        if (_reads > 1) return cursor;

        cursor.Current.Returns([new BsonDocument { { "_id", "first" }, { "count", 7 } }]);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        _reading.SetResult();
        await _release.Task;
        return cursor;
    }
}
