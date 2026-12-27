// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Imports;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_import_chunk;

/// <summary>
/// The first try stored its first event before it was interrupted. The second meets a silent key store, the third does not.
/// </summary>
public class and_the_encryption_key_fence_is_temporarily_unavailable : an_event_sequence_with_imports
{
    bool _available;
    ImportChunkAppendResult _retried;
    int _writesWhileUnavailable;

    async Task Establish()
    {
        await _log.Append(
            0,
            EventSourceType.Default,
            _events[0].EventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            _eventType,
            CorrelationId.New(),
            [ImportCausation(0)],
            [],
            [],
            DateTimeOffset.UtcNow,
            new Dictionary<EventTypeGeneration, ExpandoObject> { [_eventType.Generation] = new() },
            new Dictionary<EventTypeGeneration, EventHash>());
        _stateStorage.State.SequenceNumber = 1;
        _complianceManager.FailProtectionFor(_ => _available ? null : KeyFenceFailures.Temporary);
    }

    async Task Because()
    {
        _chunkResult = await AppendChunk(mayBeCommitted: true);
        _writesWhileUnavailable = _writes;
        _available = true;
        _retried = await AppendChunk(mayBeCommitted: true);
    }

    [Fact] void should_leave_the_chunk_to_be_retried() => _chunkResult.IsSettled.ShouldBeFalse();
    [Fact] void should_reject_no_event() => _chunkResult.Outcomes.Any(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeFalse();
    [Fact] void should_write_nothing_while_the_fence_is_unavailable() => _writesWhileUnavailable.ShouldEqual(0);
    [Fact] void should_settle_the_retry() => _retried.IsSettled.ShouldBeTrue();
    [Fact] void should_write_once_in_total() => _writes.ShouldEqual(1);
    [Fact] void should_not_append_the_event_of_the_first_try_again() => _written.Select(_ => _.EventSourceId).ShouldContainOnly(_events[1].EventSourceId, _events[2].EventSourceId);
}
