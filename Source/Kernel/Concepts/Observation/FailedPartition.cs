// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Concepts.Observation;

/// <summary>
/// Holds the state for the job to recover a failed partition.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Observation.FailedPartition")]
public class FailedPartition
{
    /// <summary>
    /// The maximum number of historical attempts - those made before the most recent retry budget reset, at index
    /// less than <see cref="AttemptsBeforeBudgetReset"/> - retained in <see cref="Attempts"/>. A partition that keeps
    /// resetting its budget discards its oldest historical attempts instead of growing its document without bound.
    /// Attempts counted against the current budget are never trimmed, so <see cref="AttemptsInCurrentBudget"/> and
    /// the attempt the current budget started from are unaffected.
    /// </summary>
    public const int MaxRetainedHistoricalAttempts = 50;

    [Id(13)]
    List<FailedPartitionAttempt> _attempts = [];

    /// <summary>
    /// Gets or sets the explicit webhook receiver policy, absent on legacy failures.
    /// </summary>
    [Id(0)]
    public WebhookFailureDisposition? WebhookDisposition { get; set; }

    /// <summary>
    /// Gets or sets the last automatic recovery that reset this episode's budget.
    /// </summary>
    [Id(1)]
    public Guid? WebhookRecoveryId { get; set; }

    /// <summary>
    /// Gets or sets the replay operation that produced the failure, absent for live and catch-up failures.
    /// </summary>
    [Id(2)]
    public ReplayEpoch? ReplayEpoch { get; set; }

    /// <summary>
    /// Gets or sets the last event the replay that produced the failure was bounded to, or null when it was not
    /// bounded or the failure did not come from a replay. Recovery stops there instead of running to the end.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(14)]
    public EventSequenceNumber? ReplayUpTo { get; set; }

    /// <summary>
    /// Unique identifier of the failed partition.
    /// </summary>
    [Id(3)]
    public FailedPartitionId Id { get; set; } = FailedPartitionId.New();

    /// <summary>
    /// Gets or sets the partition that is failed.
    /// </summary>
    [Id(4)]
    public Key Partition { get; set; } = Key.Undefined;

    /// <summary>
    /// Gets or sets the <see cref="ObserverId"/> for which this is a failed partition.
    /// </summary>
    [Id(5)]
    public ObserverId ObserverId { get; set; } = ObserverId.Unspecified;

    /// <summary>
    /// Gets or sets a collection of <see cref="FailedPartitionAttempt"/> for the failed partition.
    /// </summary>
    public IEnumerable<FailedPartitionAttempt> Attempts
    {
        get => _attempts;
        set => _attempts = new(value);
    }

    /// <summary>
    /// Gets or sets whether the failure is resolved.
    /// </summary>
    [Id(6)]
    public bool IsResolved { get; set; }

    /// <summary>
    /// Gets or sets whether the partition has been quarantined after exceeding the maximum retry attempts.
    /// A quarantined partition will not be retried automatically until explicitly cleared.
    /// </summary>
    [Id(7)]
    public bool IsQuarantined { get; set; }

    /// <summary>
    /// Gets or sets how many of <see cref="Attempts"/> were made before the retry budget was last reset.
    /// Clearing the quarantine of a partition starts a new retry budget without discarding the attempt history.
    /// </summary>
    [Id(8)]
    public int AttemptsBeforeBudgetReset { get; set; }

    /// <summary>
    /// Gets or sets the exact recovery cursor, or null for an entry written before initialization.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(9)]
    public FailedPartitionRecoveryCursor? RecoveryCursor { get; set; }

    /// <summary>
    /// Gets or sets the recovery owner, assigned only when initialized recovery work starts.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(10)]
    public FailedPartitionRecoveryOwner? RecoveryOwner { get; set; }

    /// <summary>
    /// Gets or sets the handler hold, independently of the attempt history and quarantine budget.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(11)]
    public FailedPartitionHold? Hold { get; set; }

    /// <summary>
    /// Gets or sets the durable deadline for the next delivery, independently of attempts.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(12)]
    public PartitionDeferral? Deferral { get; set; }

    /// <summary>
    /// Gets or sets the durable start of the next retry, absent on legacy entries.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Id(15)]
    public FailedPartitionRetryStart? RetryStart { get; set; }

    /// <summary>
    /// Gets the retry position, falling back to the earliest retained actual position for legacy entries.
    /// </summary>
    [JsonIgnore]
    public EventSequenceNumber EffectiveRetryStart => RetryStart?.Position ?? (_attempts.Count == 0
        ? Deferral?.ResumeFrom ?? RecoveryCursor?.Position ?? EventSequenceNumber.Unavailable
        : _attempts.Where(attempt => attempt.SequenceNumber.IsActualValue)
            .MinBy(attempt => attempt.SequenceNumber.Value)?.SequenceNumber ?? EventSequenceNumber.Unavailable);

    /// <summary>
    /// Gets the position a retry starts from for a type of observer.
    /// </summary>
    /// <param name="observerType">The <see cref="ObserverType"/> of the observer that failed.</param>
    /// <returns>The <see cref="EventSequenceNumber"/> to retry from.</returns>
    /// <remarks>
    /// An entry without a <see cref="RetryStart"/> does not tell whether the events after the earliest attempt were handled.
    /// A projection or reducer that handles them again can count them twice, so it starts where the version that stored
    /// the entry would have started: at the deferral, or else at the last attempt.
    /// </remarks>
    public EventSequenceNumber GetRetryStartFor(ObserverType observerType)
    {
        if (RetryStart is not null || observerType is not (ObserverType.Projection or ObserverType.Reducer)) return EffectiveRetryStart;
        if (Deferral?.ResumeFrom is { IsActualValue: true } resumeFrom) return resumeFrom;
        return _attempts.LastOrDefault(attempt => attempt.SequenceNumber.IsActualValue)?.SequenceNumber ?? EffectiveRetryStart;
    }

    /// <summary>
    /// Gets the retry position and the recovery cursor's mode and boundary, defaulting to live.
    /// </summary>
    [JsonIgnore]
    public FailedPartitionRecoveryCursor EffectiveRecoveryCursor => RecoveryCursor is { } cursor
        ? new(EffectiveRetryStart, cursor.Mode, cursor.ReplayBoundary)
        : new(EffectiveRetryStart, FailedPartitionRecoveryMode.Live, null);

    /// <summary>
    /// Gets the number of attempts counted against the current retry budget, which is the attempts made since the
    /// budget was last reset.
    /// </summary>
    public int AttemptsInCurrentBudget => Math.Max(0, _attempts.Count - AttemptsBeforeBudgetReset);

    /// <summary>
    /// Gets the last attempt for the failed partition.
    /// </summary>
    public FailedPartitionAttempt LastAttempt => _attempts.LastOrDefault() ?? FailedPartitionAttempt.NoAttempt;

    /// <summary>
    /// Add an attempt to the failed partition.
    /// </summary>
    /// <param name="attempt">Attempt to add.</param>
    public void AddAttempt(FailedPartitionAttempt attempt)
    {
        _attempts.Add(attempt);

        var excessHistoricalAttempts = AttemptsBeforeBudgetReset - MaxRetainedHistoricalAttempts;
        if (excessHistoricalAttempts <= 0) return;

        _attempts.RemoveRange(0, excessHistoricalAttempts);
        AttemptsBeforeBudgetReset -= excessHistoricalAttempts;
    }
}
