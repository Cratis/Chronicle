// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_stored_failure_fails_again_after_the_move : given.a_live_observer_with_guarded_state
{
    readonly given.RecordingObserverLogger _logs = new();
    Exception? _callFailure;
    Exception? _turnFailure;

    protected override ILogger<Observer> CreateLogger() => _logs;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 600 };

    async Task Establish()
    {
        await _observer.PartitionFailed("failing-partition", 42UL, ["failure"], "stack trace");
        _eventStoreNamespaceStorage.FailedPartitions.ClearReceivedCalls();
        _failedPartitionsStorageStats.ResetCounts();
    }

    async Task Because()
    {
        await MoveDefinition();
        _callFailure = await Catch.Exception(() => _observer
            .PartitionFailed("failing-partition", 7777UL, ["late failure"], "stack trace")
            .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        _turnFailure = await Catch.Exception(() => _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] void should_leave_in_the_following_turn() => _turnFailure.ShouldBeNull();
    [Fact] async Task should_not_save_the_stored_failure_again() => await _eventStoreNamespaceStorage.FailedPartitions.DidNotReceive().Save(Arg.Any<ObserverId>(), Arg.Any<FailedPartitions>());
    [Fact] void should_not_write_the_failed_partitions() => _failedPartitionsStorageStats.Writes.ShouldEqual(0);
    [Fact] void should_warn_once_about_the_failure_that_was_not_stored() => _logs.Warnings.Count(warning =>
        warning.Contains("failing-partition", StringComparison.Ordinal) &&
        warning.Contains("7777", StringComparison.Ordinal) &&
        warning.Contains(_observerId.ToString(), StringComparison.Ordinal)).ShouldEqual(1);
}
