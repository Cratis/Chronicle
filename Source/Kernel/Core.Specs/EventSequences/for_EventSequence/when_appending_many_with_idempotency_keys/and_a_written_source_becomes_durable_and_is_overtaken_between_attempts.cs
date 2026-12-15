// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_a_written_source_becomes_durable_and_is_overtaken_between_attempts : given.an_idempotent_batch
{
    int _attempts;

    void Establish()
    {
        CheckedScopes();
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(call => Task.FromResult<EventSequenceNumber>(_attempts > 0 && call.ArgAt<EventSourceId?>(1) == _events[0].EventSourceId ? 7 : EventSequenceNumber.Unavailable));
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(_ =>
        {
            _attempts++;
            DurableAt(0, 4);
            return (Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>)(AppendManyStorageFailure)new IdentitiesAlreadyDurable(_durable);
        });
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_refuse_the_batch() => _batchResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_durable_source() => _batchResult.Result.ConcurrencyViolations.Select(_ => _.EventSourceId).ShouldContain(_events[0].EventSourceId);
    [Fact] void should_attempt_storage_only_once() => _attempts.ShouldEqual(1);
}
