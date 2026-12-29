// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_another_writer_flushes_a_failing_write_of_the_same_event_source(MongoDBFixture fixture) : given.a_failing_flush_started_by_another_writer(fixture)
{
    async Task Because()
    {
        await DuringTheFlush(async () => _failures = (await _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(1001, 1001UL), 1001UL, SinkWriteMode.Always)).ToArray());
        _remainingFailures = (await _sink.EndBulk()).ToArray();
    }

    [Fact] void should_report_the_event_source_as_failed() => _failures.Single().EventSourceId.Value.ShouldEqual(_eventSourceId.Value);
    [Fact] void should_fail_it_from_the_first_event() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(1UL);
    [Fact] async Task should_leave_the_second_event_to_the_replay() => (await Document(_futureKey)).ShouldBeNull();
    [Fact] void should_report_the_failure_at_most_twice() => (_failures.Length + _failuresOfTheOtherWriter.Length).ShouldBeLessThanOrEqual(2);
    [Fact] void should_not_report_the_failure_again() => _remainingFailures.ShouldBeEmpty();
}
