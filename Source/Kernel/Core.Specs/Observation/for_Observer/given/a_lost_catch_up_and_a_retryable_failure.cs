// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The lost catch-up is not quarantined, so only its stored text says that a retry can not recover it.
/// </summary>
public class a_lost_catch_up_and_a_retryable_failure : an_observer_with_subscription
{
    protected const string LostPartition = "lost";
    protected const string RetryablePartition = "retryable";

    void Establish()
    {
        _failedPartitionsState.RegisterAttempt((Key)LostPartition, EventSequenceNumber.Unavailable, [lost_catch_up.StoredText], string.Empty);
        _failedPartitionsState.RegisterAttempt((Key)LostPartition, 42UL, ["The replay failed"], string.Empty);
        _failedPartitionsState.RegisterAttempt((Key)RetryablePartition, 42UL, ["Failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 2 };
    }

    protected Task<IGrainReminder?> RetryReminderOf(string partition) => _observer.GetReminder(Observer.PartitionReminderName(FailureOf(partition).Id))!;

    protected FailedPartition FailureOf(string partition) => _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == (Key)partition);
}
