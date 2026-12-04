// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_sequence_numbers_keep_colliding : given.an_idempotent_batch
{
    void Establish() => _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(call =>
        (Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>)(AppendManyStorageFailure)new DuplicateEventSequenceNumber(call.Arg<IEnumerable<EventToAppendToStorage>>().Last().SequenceNumber.Next()));

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_fail_with_sequence_number_collisions_persisted() => _batchResult.Result.Errors.ShouldContainOnly(AppendError.SequenceNumberCollisionsPersisted);
    [Fact] void should_not_settle_any_key_as_written() => _batchResult.Outcomes.ShouldBeEmpty();
    [Fact] async Task should_attempt_exactly_the_cap() => await _publications.Received(EventSequence.MaxSequenceNumberCollisionAttempts).AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>());
}
