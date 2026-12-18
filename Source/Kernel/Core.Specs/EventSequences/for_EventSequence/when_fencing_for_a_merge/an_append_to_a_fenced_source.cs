// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class an_append_to_a_fenced_source : given.an_event_sequence
{
    AppendResult _result;

    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_refuse_the_append_retryably()
    {
        _result.IsSuccess.ShouldBeFalse();
        _result.Errors.ShouldContainOnly(AppendError.EventSourceIsBeingMerged);
        _result.IsRetryable.ShouldBeTrue();
        _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(1));
    }

    [Fact] async Task should_leave_the_log_unchanged() => (await _eventSequence.GetNextSequenceNumber()).ShouldEqual(EventSequenceNumber.First);
}
