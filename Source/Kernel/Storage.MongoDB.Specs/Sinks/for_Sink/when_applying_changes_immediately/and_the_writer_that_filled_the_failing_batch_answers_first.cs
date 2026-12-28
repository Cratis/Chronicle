// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// The failing batch holds events of two event sources. A write of the first one waits for that batch and for a later one, so the
/// writer that filled the failing batch is told first. What it is told may not depend on the write that still waits.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_writer_that_filled_the_failing_batch_answers_first(MongoDBFixture fixture) : given.a_failing_flush_started_by_another_writer(fixture)
{
    const string OtherFailingEventSource = "root-2";
    readonly Key _laterKey = new("later", ArrayIndexers.NoIndexers);
    readonly ManualResetEventSlim _releaseLaterBatch = new();
    bool _waitedForTheLaterBatch;

    Task Establish()
    {
        // The rest of the failing batch is sent again, so the later batch is known by what it wrote and not by its number.
        _afterBatch = _ =>
        {
            if (_collection.CountDocuments(Builders<BsonDocument>.Filter.Eq("_id", _laterKey.Value.ToString())) > 0)
            {
                _releaseLaterBatch.Wait(TimeSpan.FromSeconds(10));
            }
        };
        return _collection.InsertOneAsync(new BsonDocument { { "_id", "also-existing" }, { "count", 2 } });
    }

    async Task Because()
    {
        var otherWriter = ReachThreshold();
        await _batchStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await _sink.ApplyChanges(_laterKey, Changes(3000), 1001UL);
        var immediate = _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(1002, 1002UL), 1002UL, SinkWriteMode.Always);
        _releaseBatch.SetResult();
        _failuresOfTheOtherWriter = (await otherWriter).ToArray();
        _waitedForTheLaterBatch = !immediate.IsCompleted;
        _releaseLaterBatch.Set();
        _failures = (await immediate).ToArray();
        _remainingFailures = (await _sink.EndBulk()).ToArray();
    }

    void Destroy() => _releaseLaterBatch.Dispose();

    [Fact] void should_still_be_waiting_when_the_other_writer_is_told() => _waitedForTheLaterBatch.ShouldBeTrue();
    [Fact] void should_tell_the_other_writer_about_every_failed_event_source() => _failuresOfTheOtherWriter.Select(failure => failure.EventSourceId.Value).ShouldContainOnly([_eventSourceId.Value, OtherFailingEventSource]);
    [Fact] void should_tell_the_waiting_writer_why_it_was_skipped() => _failures.Single().EventSourceId.Value.ShouldEqual(_eventSourceId.Value);
    [Fact] void should_fail_the_event_source_from_the_first_event_both_times() => _failures.Concat(_failuresOfTheOtherWriter).Where(failure => Equals(failure.EventSourceId.Value, _eventSourceId.Value)).Select(failure => failure.EventSequenceNumber.Value).ShouldContainOnly([1UL, 1UL]);
    [Fact] async Task should_leave_the_waiting_write_to_the_replay() => (await Document(_futureKey)).ShouldBeNull();
    [Fact] void should_not_report_a_failure_again_when_closing() => _remainingFailures.ShouldBeEmpty();
}
