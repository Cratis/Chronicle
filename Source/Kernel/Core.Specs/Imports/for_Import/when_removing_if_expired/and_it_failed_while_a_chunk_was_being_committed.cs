// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_removing_if_expired;

/// <summary>
/// The commit had started but not reported a chunk, so the events of that chunk may be in the event sequence.
/// </summary>
public class and_it_failed_while_a_chunk_was_being_committed : given.an_import
{
    bool _removed;

    async Task Establish()
    {
        await Begin();
        await StageChunk(0, 1);
        await _grain.Complete(1, 1);
        await _grain.CommitStarted(EventSequenceNumber.First);
        await _grain.Fail("stopped");
        _time.Now += TimeSpan.FromHours(25);
    }

    async Task Because()
    {
        _removed = await _grain.RemoveIfExpired();
        _result = await _grain.Begin(EventSequenceId.Log, OnInvalidEvent.Reject);
    }

    [Fact] void should_keep_it() => _removed.ShouldBeFalse();
    [Fact] void should_return_the_failed_import_when_begun_again() => (_result.IsSuccess, _result.Record!.State).ShouldEqual((true, ImportState.Failed));
}
