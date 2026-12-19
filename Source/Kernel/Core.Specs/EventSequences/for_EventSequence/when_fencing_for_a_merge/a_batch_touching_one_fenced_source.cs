// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class a_batch_touching_one_fenced_source : given.appending_many_events
{
    AppendManyResult _result;

    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), [_events[1].EventSourceId]);

    async Task Because() => _result = await _eventSequence.AppendMany(_events, CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));

    [Fact] void should_refuse_the_batch_retryably()
    {
        _result.IsSuccess.ShouldBeFalse();
        _result.Errors.ShouldContainOnly(AppendError.EventSourceIsBeingMerged);
        _result.IsRetryable.ShouldBeTrue();
    }

    [Fact] async Task should_not_store_any_of_the_events() => await _eventSequenceStorage.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>());
}
