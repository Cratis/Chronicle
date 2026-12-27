// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_removing_if_expired;

public class and_it_completed : given.an_import
{
    bool _removed;

    async Task Establish()
    {
        await Begin();
        await StageChunk(0, 1);
        await _grain.Complete(1, 1);
        await _grain.CommitStarted(EventSequenceNumber.First);
        await _grain.ChunkCommitted(0, [new(0, "event-type+1", ImportEventOutcomeKind.Appended, EventSequenceNumber.First, [])]);
        await _grain.CommitCompleted();
        _time.Now += TimeSpan.FromHours(25);
    }

    async Task Because()
    {
        _removed = await _grain.RemoveIfExpired();
        _result = await _grain.Begin(EventSequenceId.Log, OnInvalidEvent.Reject);
    }

    [Fact] void should_keep_it() => _removed.ShouldBeFalse();
    [Fact] void should_return_the_completed_import_when_begun_again() => (_result.IsSuccess, _result.Record!.State, _result.Record.EventsCommitted).ShouldEqual((true, ImportState.Completed, 1L));
    [Fact] void should_not_accept_its_events_again() => Record.State.AcceptsChunks().ShouldBeFalse();
    [Fact] void should_not_start_another_commit() => _startedJobs.Count.ShouldEqual(1);
}
