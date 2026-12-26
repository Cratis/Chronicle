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
    }

    async Task Because() => await _retention.Sweep();

    [Fact] async Task should_abandon_an_open_import_that_outlived_the_retention() => await _grains[_openAndIdle].Received(1).AbandonIfExpired();
    [Fact] async Task should_fail_a_commit_that_stopped_making_progress() => await _grains[_committingAndStalled].Received(1).FailIfStalled();
    [Fact] async Task should_leave_a_commit_that_is_making_progress() => await _grains[_committingAndBusy].DidNotReceive().FailIfStalled();
    [Fact] async Task should_have_an_import_that_ended_longer_ago_than_the_retention_decide_whether_it_is_removed() => await _grains[_failedLongAgo].Received(1).RemoveIfExpired();
    [Fact] async Task should_keep_an_import_that_ended_recently() => await _grains[_failedRecentlyWithAnOrphanChunk].DidNotReceive().RemoveIfExpired();
    [Fact] async Task should_never_ask_to_remove_an_import_that_completed() => await _grains[_keptLongAgoWithAnOrphanChunk].DidNotReceive().RemoveIfExpired();
    [Fact] async Task should_never_ask_to_remove_an_import_that_failed_after_its_commit_started() => await _grains[_failedDuringItsCommitLongAgo].DidNotReceive().RemoveIfExpired();
    [Fact] async Task should_discard_staging_left_behind_by_an_ended_import() => (await _imports.GetChunkSummaries(_failedRecentlyWithAnOrphanChunk)).ShouldBeEmpty();
    [Fact] async Task should_discard_staging_left_behind_by_an_import_whose_record_is_kept() => (await _imports.GetChunkSummaries(_keptLongAgoWithAnOrphanChunk)).ShouldBeEmpty();
}
