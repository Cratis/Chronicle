// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_a_guard_only_scope_is_overtaken_between_attempts : given.an_idempotent_batch
{
    EventSourceId _guardSource = "guard-only-source";
    int _attempts;

    void Establish()
    {
        _batchScopes = new(new Dictionary<EventSourceId, ConcurrencyScope>
        {
            [_guardSource] = new ConcurrencyScope(EventSequenceNumber.First, true, null, null, null, null)
        });
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(call => Task.FromResult(_attempts > 0 && call.ArgAt<EventSourceId?>(1) == _guardSource ? (EventSequenceNumber)7 : EventSequenceNumber.Unavailable));
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(call =>
        {
            _attempts++;
            DurableAt(0, 4);
            return (Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>)(AppendManyStorageFailure)new IdentitiesAlreadyDurable(_durable);
        });
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_refuse_the_batch() => _batchResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_guard_source() => _batchResult.Result.ConcurrencyViolations.Select(_ => _.EventSourceId).ShouldContain(_guardSource);
    [Fact] void should_attempt_storage_only_once() => _attempts.ShouldEqual(1);
}
