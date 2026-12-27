// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_outcome_of_a_queued_write_of_the_same_event_source_is_unknown(MongoDBFixture fixture) : given.two_events_of_one_event_source(fixture)
{
    async Task Establish()
    {
        _firstBatchError = _unavailable;
        await BufferTheFirstEvent();
    }

    Task Because() => WriteTheSecondEventImmediately();

    [Fact] void should_report_the_event_source_as_failed() => _failures.Single().EventSourceId.Value.ShouldEqual(_eventSourceId.Value);
    [Fact] void should_fail_it_from_the_first_event() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(1UL);
    [Fact] void should_say_that_the_outcome_is_unknown() => _failures.Single().OutcomeUnknown.ShouldBeTrue();
    [Fact] async Task should_leave_the_second_event_to_the_replay() => (await Document(_futureKey)).ShouldBeNull();
    [Fact] void should_not_report_the_failure_again() => _remainingFailures.ShouldBeEmpty();
}
