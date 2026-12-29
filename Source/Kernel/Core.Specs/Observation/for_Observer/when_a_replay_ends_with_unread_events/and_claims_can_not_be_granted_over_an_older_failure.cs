// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_claims_can_not_be_granted_over_an_older_failure : given.an_observer_with_an_unfinished_replay
{
    FailedPartition _failure;
    FailedPartitionRetryStart _oldStart;
    readonly ReplayEpoch _olderReplay = new(Guid.NewGuid());
    int _failureWritesAtConclusion;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        _failure = _failedPartitionsState.RegisterAttempt(_partlyRead, 30UL, ["failure"], string.Empty);
        _failure.ReplayEpoch = _olderReplay;
        _failure.ReplayUpTo = 35UL;
        _oldStart = _failure.RetryStart!;
        _stateStorage.State = _faultable.Persisted! with
        {
            PartitionClaims = [new(null!, ClaimHolderKind.PartitionCatchUp, null, new(2UL), 30UL, [])]
        };
        await _stateStorage.WriteStateAsync();
        await Crash();
        _observer.SetSubscription(subscription);
        _failure = _failedPartitionsState.Partitions.Single();
        _failedPartitionsStorageStats.ResetCounts();
        _faultable.Writing = state =>
        {
            if (state.LastConcludedReplayJob == _replayJob) _failureWritesAtConclusion = _failedPartitionsStorageStats.Writes;
        };
    }

    async Task Because() => await ReportEndOfReplay();

    [Fact] void should_store_the_rewound_retry_before_concluding() => _failureWritesAtConclusion.ShouldEqual(1);
    [Fact] void should_retry_from_the_first_unread_event() => _failure.RetryStart!.Position.ShouldEqual((EventSequenceNumber)21UL);
    [Fact] void should_replace_the_retry_start_token() => _failure.RetryStart!.Token.ShouldNotEqual(_oldStart.Token);
    [Fact] void should_keep_the_older_replay_epoch() => _failure.ReplayEpoch.ShouldEqual(_olderReplay);
    [Fact] void should_keep_the_bound_that_includes_the_older_failure() => _failure.ReplayUpTo.ShouldEqual((EventSequenceNumber)35UL);
}
