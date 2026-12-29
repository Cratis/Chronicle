// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class and_the_taken_numbers_hold_its_events_in_another_stream : given.an_append_with_settlement
{
    void Establish()
    {
        _reportTakenAfterFirstWrite = true;
        _storedAs = context => context with { EventStreamId = "another-stream" };
    }

    async Task Because() => await AppendBatch();

    [Fact] void should_report_an_unknown_outcome() => _batchResult.Errors.ShouldContainOnly(AppendError.AppendOutcomeUnknown);
    [Fact] void should_not_append_again() => _writes.ShouldEqual(1);
}
