// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobId = Cratis.Choreography.Jobs.JobId;
using StartJobError = Cratis.Choreography.Jobs.StartJobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_key_store_cannot_answer;

public class and_a_webhook_is_held_past_its_retry_budget : given.a_webhook_observer
{
    readonly List<TimeSpan> _delays = [];
    FailedPartition _failure;

    protected override Observers CreateWebhookRetryConfig() => new() { WriteCoalescingInterval = 0, MaxRetryAttempts = 2, QuarantineOnFailedPartitionCount = 1, RetryBudget = TimeSpan.FromHours(24) };

    async Task Establish()
    {
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await _observer.PartitionFailed("partition", 42UL, ["held"], string.Empty, FailureKind.ProtectedContentUnavailable, _failure?.Id, _failure?.Deferral?.Id);
            _failure = _failedPartitionsState.Partitions.Single();
            _delays.Add(_failure.Deferral!.Until - DateTimeOffset.UtcNow);
            _failure.LastAttempt.Occurred = DateTimeOffset.UtcNow.AddHours(-25);
        }

        var now = DateTimeOffset.UtcNow;
        _failure.Deferral = new(Guid.NewGuid(), PartitionDeferralReason.RetryBackoff, now.AddMinutes(-2), now.AddMinutes(-1), new(42));
    }

    Task Because() => _observer.ReceiveReminder(Observer.PartitionReminderName(_failure.Id), default);

    [Fact] void should_not_park_the_partition() => _failure.IsQuarantined.ShouldBeFalse();
    [Fact] void should_not_quarantine_the_observer() => _stateStorage.State.RunningState.ShouldNotEqual(ObserverRunningState.Quarantined);
    [Fact] void should_back_off_further_the_longer_the_outage_lasts() => (_delays[^1] > _delays[0]).ShouldBeTrue();
    [Fact] void should_retry_without_a_manual_step() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
