// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

public class when_sweeping : given.an_import_retention
{
    ImportId _openAndIdle;
    ImportId _committingAndStalled;
    ImportId _committingAndBusy;
    ImportId _failedLongAgo;
    ImportId _failedRecentlyWithAnOrphanChunk;
    ImportId _keptLongAgoWithAnOrphanChunk;
    ImportId _failedDuringItsCommitLongAgo;
    ImportId _completedWithoutStaging;

    async Task Establish()
    {
        _openAndIdle = await Import(ImportState.Staging, LongAgo);
        _committingAndStalled = await Import(ImportState.Committing, LongAgo);
        _committingAndBusy = await Import(ImportState.Committing, _time.Now);
        _failedLongAgo = await Import(ImportState.Failed, LongAgo);
        _failedRecentlyWithAnOrphanChunk = await Import(ImportState.Failed, _time.Now);
        await _imports.AddChunk(new StagedImportChunk(_failedRecentlyWithAnOrphanChunk, 0, 0, 0, [], []));
        _keptLongAgoWithAnOrphanChunk = await Import(ImportState.Completed, LongAgo);
        await _imports.AddChunk(new StagedImportChunk(_keptLongAgoWithAnOrphanChunk, 0, 0, 0, [], []));
        _failedDuringItsCommitLongAgo = await Import(ImportState.Failed, LongAgo, commitStartedAt: 42);
        _completedWithoutStaging = await Import(ImportState.Completed, LongAgo);
    }

    async Task Because() => await _retention.Sweep();

    [Fact] async Task should_abandon_an_open_import_that_outlived_the_retention() => await _grains[_openAndIdle].Received(1).AbandonIfExpired();
    [Fact] async Task should_fail_a_commit_that_stopped_making_progress() => await _grains[_committingAndStalled].Received(1).FailIfStalled();
    [Fact] async Task should_leave_a_commit_that_is_making_progress() => await _grains[_committingAndBusy].DidNotReceive().FailIfStalled();
    [Fact] async Task should_have_an_import_that_ended_longer_ago_than_the_retention_decide_what_is_discarded() => await _grains[_failedLongAgo].Received(1).DiscardIfEnded();
    [Fact] async Task should_have_an_import_with_staging_left_behind_decide_what_is_discarded() => await _grains[_failedRecentlyWithAnOrphanChunk].Received(1).DiscardIfEnded();
    [Fact] async Task should_have_a_kept_import_with_staging_left_behind_decide_what_is_discarded() => await _grains[_keptLongAgoWithAnOrphanChunk].Received(1).DiscardIfEnded();
    [Fact] void should_not_call_a_completed_import_without_staging() => _grains[_completedWithoutStaging].ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_call_a_kept_failed_import_without_staging() => _grains[_failedDuringItsCommitLongAgo].ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_never_call_the_removal_of_earlier_versions() => _grains.Values.SelectMany(_ => _.ReceivedCalls()).Any(_ => _.GetMethodInfo().Name == nameof(IImport.RemoveIfExpired)).ShouldBeFalse();
    [Fact] async Task should_leave_removing_staging_to_the_import() => (await _imports.GetChunkSummaries(_failedRecentlyWithAnOrphanChunk)).Count().ShouldEqual(1);
}
