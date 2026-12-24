// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_window_has_a_reported_failure(MongoDBFixture fixture) : given.a_bulk_sink(fixture)
{
    FailedPartition[] _reported;
    FailedPartition[] _failures;
    bool _futureWasWritten;
    Exception _laterFlushError;

    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, Changes(1), 1UL);
        _reported = (await _sink.FlushBulk()).FailedPartitions.ToArray();
    }

    async Task Because()
    {
        _failures = (await _sink.ApplyChangesImmediately(_futureKey, Changes(2), 2UL, SinkWriteMode.Always)).ToArray();
        _futureWasWritten = (await Document(_futureKey))?["count"].AsInt32 == 2;
        _laterFlushError = await Catch.Exception(_sink.FlushBulk);
    }

    [Fact] void should_have_reported_the_failed_write_at_the_first_flush() => _reported.Single().EventSourceId.ShouldEqual(_queuedKey);
    [Fact] void should_not_report_the_failure_again() => _failures.ShouldBeEmpty();
    [Fact] void should_store_the_immediate_write_before_returning() => _futureWasWritten.ShouldBeTrue();
    [Fact] void should_keep_the_window_marked_as_failed() => _laterFlushError.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
