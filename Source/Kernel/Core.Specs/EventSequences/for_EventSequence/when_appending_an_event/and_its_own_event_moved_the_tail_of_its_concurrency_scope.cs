// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_its_own_event_moved_the_tail_of_its_concurrency_scope : given.an_append_with_settlement
{
    void Establish()
    {
        _reportTakenAfterFirstWrite = true;
        _eventSequenceStorage.GetTailSequenceNumber(null, _eventSourceId, null, null, null)
            .Returns(_ => _writes == 0 ? EventSequenceNumber.Unavailable : EventSequenceNumber.First);
    }

    async Task Because() => _result = await _eventSequence.Append(
        EventSourceType.Default,
        _eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        _eventType,
        new JsonObject(),
        CorrelationId.New(),
        [],
        Identity.System,
        [],
        new ConcurrencyScope(EventSequenceNumber.BeforeFirst, true, null, null, null, null));

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_report_a_concurrency_violation() => _result.HasConcurrencyViolations.ShouldBeFalse();
    [Fact] void should_store_the_event_once() => _log.Events.Count.ShouldEqual(1);
}
