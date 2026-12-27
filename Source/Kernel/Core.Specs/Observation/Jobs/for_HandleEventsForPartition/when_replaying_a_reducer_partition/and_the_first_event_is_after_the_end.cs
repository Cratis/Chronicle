// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_first_event_is_after_the_end : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [3UL];
        _performState.RebuildsReadModel = false;
        _performState.ReadsThrough = 2UL;
    }

    Task Because() => Perform();

    [Fact] void should_not_call_the_reducer() => _storedCountsWhileReducing.ShouldBeEmpty();
    [Fact] void should_succeed() => (_result.TryGetResult(out var stepResult) && !stepResult.TryGetError(out _)).ShouldBeTrue();

    [Fact]
    void should_report_that_nothing_was_handled() => (_result.TryGetResult(out var stepResult) &&
        HandleEventsStepResults.ReadProgress(stepResult, new())?.LastHandledEventSequenceNumber.IsActualValue == false).ShouldBeTrue();
}
