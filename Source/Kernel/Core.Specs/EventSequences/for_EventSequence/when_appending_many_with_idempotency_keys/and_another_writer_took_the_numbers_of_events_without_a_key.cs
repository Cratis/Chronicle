// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_another_writer_took_the_numbers_of_events_without_a_key : given.an_idempotent_batch
{
    void Establish()
    {
        _batchKeys = [new("one"), null, null];
        AnotherWriterHoldsTheTakenNumbers();
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(call =>
        {
            _writes++;
            _written = call.Arg<IEnumerable<EventToAppendToStorage>>().ToList();
            return _writes == 1
                ? (Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>)(AppendManyStorageFailure)new DuplicateEventSequenceNumber(7UL)
                : Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success(AppendedEventsFrom(_written));
        });
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_succeed() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_write_again() => _writes.ShouldEqual(2);
    [Fact] void should_use_the_next_available_numbers() => _written.Select(_ => _.SequenceNumber.Value).ShouldEqual([7UL, 8UL, 9UL]);
}
