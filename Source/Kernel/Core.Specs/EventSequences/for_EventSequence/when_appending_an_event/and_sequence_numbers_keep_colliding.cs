// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_sequence_numbers_keep_colliding : given.a_single_append_retry
{
    void Establish() => _storageCollisions = EventSequence.MaxSequenceNumberCollisionAttempts;
    async Task Because() => _result = await AppendWithScope();

    [Fact] void should_fail_with_sequence_number_collisions_persisted() => _result.Errors.ShouldContainOnly(AppendError.SequenceNumberCollisionsPersisted);
    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_attempt_exactly_the_cap() => _attempts.ShouldEqual(EventSequence.MaxSequenceNumberCollisionAttempts);
    [Fact] async Task should_look_up_the_owner_once_per_collision() => await _eventSequenceStorage.Received(EventSequence.MaxSequenceNumberCollisionAttempts).ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>());
}
