// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_the_commit_result_is_unknown_and_a_later_slot_holds_another_key : given.an_idempotent_batch
{
    void Establish()
    {
        _publications.TryGetPublications(Arg.Any<IEnumerable<string>>()).Returns(call => _log.TryGetPublications(call.Arg<IEnumerable<string>>()));
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>())
            .Returns(call => StoreAnotherKeyLastAndLoseTheOutcome(call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray()));
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_not_succeed() => _batchResult.Result.IsSuccess.ShouldBeFalse();
    [Fact] async Task should_not_deliver_the_batch_as_its_own() => await _appendedEventsQueues.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> StoreAnotherKeyLastAndLoseTheOutcome(EventToAppendToStorage[] events)
    {
        events[^1] = events[^1] with { Identity = events[^1].Identity! with { Id = "other" } };
        await _log.AppendManyWithIdentities(events);
        throw new given.SimulatedStorageError();
    }
}
