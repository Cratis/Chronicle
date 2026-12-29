// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_failure_reaches_the_quarantine_threshold_after_the_move : given.a_live_observer_with_guarded_state
{
    readonly given.RecordingObserverLogger _logs = new();
    Exception? _callFailure;

    protected override ILogger<Observer> CreateLogger() => _logs;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, QuarantineOnFailedPartitionCount = 1 };

    void Establish()
    {
        _jobsManager.ClearReceivedCalls();
        _failedPartitionsStorageStats.ResetCounts();
    }

    async Task Because()
    {
        await MoveDefinition();
        _callFailure = await Catch.Exception(() => _observer
            .PartitionFailed("failing-partition", 7777UL, ["failure"], "stack trace")
            .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] async Task should_not_quarantine_the_observer() => (await _observer.IsObserverQuarantined()).ShouldBeFalse();
    [Fact] void should_not_stop_jobs() => _jobsManager.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_store_the_failure() => _failedPartitionsStorageStats.Writes.ShouldEqual(0);
    [Fact] void should_warn_once_about_the_failure_that_was_not_stored() => _logs.Warnings.Count(warning =>
        warning.Contains("failing-partition", StringComparison.Ordinal) &&
        warning.Contains("7777", StringComparison.Ordinal) &&
        warning.Contains(_observerId.ToString(), StringComparison.Ordinal)).ShouldEqual(1);
}
