// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Tracks the failure starts covered by a fresh replay.
/// </content>
public partial class Observer
{
    readonly Dictionary<JobId, IReadOnlyDictionary<Key, Guid?>> _retryStartsCoveredByReplay = [];
    readonly HashSet<FailedPartitionId> _warnedAboutLegacyRetryStarts = [];
    JobId _retryStartsCoveringFullReplay = JobId.NotSet;

    /// <summary>
    /// Captures the failures a fresh full replay will cover, before it starts.
    /// </summary>
    /// <returns>The token (possibly absent) for each covered partition.</returns>
    internal IReadOnlyDictionary<Key, Guid?> CaptureRetryStartsForReplay()
    {
        var coveredStarts = new Dictionary<Key, Guid?>();
        foreach (var group in Failures.Partitions.GroupBy(failure => failure.Partition))
        {
            var token = group.First().RetryStart?.Token;
            if (group.All(failure => failure.RetryStart?.Token == token)) coveredStarts[group.Key] = token;
        }
        return coveredStarts;
    }

    /// <summary>
    /// Associates a fresh full replay job with the failures that existed before it started.
    /// </summary>
    /// <param name="jobId">The replay job that started.</param>
    /// <param name="coveredStarts">The starts it covers.</param>
    internal void RecordFullReplayRetryStarts(JobId jobId, IReadOnlyDictionary<Key, Guid?> coveredStarts)
    {
        ForgetFullReplayRetryStarts();
        if (jobId == JobId.NotSet) return;
        _retryStartsCoveringFullReplay = jobId;
        _retryStartsCoveredByReplay[jobId] = coveredStarts;
    }

    /// <summary>
    /// Gets whether a retry was started for what the failure records now.
    /// </summary>
    /// <param name="failure">The current failure.</param>
    /// <param name="retryStart">The event sequence number the retry started from.</param>
    /// <param name="recoveryToken">The token the retry holds, or null for a retry stored by an earlier version.</param>
    /// <returns>True if the retry covers every event the failure still has to handle.</returns>
    static bool CoversRetryStart(FailedPartition failure, EventSequenceNumber retryStart, Guid? recoveryToken) =>
        recoveryToken == failure.RetryStart?.Token &&
        (recoveryToken is not null || retryStart <= failure.EffectiveRetryStart);

    bool CoversRetryStart(Key partition, PartitionFailureContext context, FailedPartition failure)
    {
        var currentToken = failure.RetryStart?.Token;
        if (context.RecoveryToken is { } token) return token == currentToken;
        return context.ReplayJobId is { } job &&
            _retryStartsCoveredByReplay.TryGetValue(job, out var coveredStarts) &&
            coveredStarts.TryGetValue(partition, out var coveredToken) && coveredToken == currentToken;
    }

    bool IsOutdated(Key partition, RetryCompletion completion) =>
        completion.RetryStart is { } retryStart &&
        Failures.TryGet(partition, out var failure) &&
        !CoversRetryStart(failure, retryStart, completion.RecoveryToken);

    void ForgetFullReplayRetryStarts()
    {
        _retryStartsCoveredByReplay.Remove(_retryStartsCoveringFullReplay);
        _retryStartsCoveringFullReplay = JobId.NotSet;
    }

    void ForgetPartitionReplayRetryStarts(Key partition)
    {
        if (_partitionReplayJobs.TryGetValue(partition, out var job)) _retryStartsCoveredByReplay.Remove(job);
    }

    bool ReplayCanClearRetryStart(FailedPartition failure, EventSequenceNumber handledTo, HashSet<EventTypeId> replayedEventTypes, bool replayedWildcard)
    {
        var retryStart = failure.EffectiveRetryStart;
        return retryStart <= handledTo &&
            (replayedWildcard || retryStart == failure.LastAttempt.SequenceNumber ||
                (!ReaderScope.IsWildcard && Definition.EventTypes.All(type => replayedEventTypes.Contains(type.Id))));
    }

    void WarnAboutLegacyRetryStart(FailedPartition failure)
    {
        if (failure.RetryStart is null && failure.Attempts.Count() >= FailedPartition.MaxRetainedHistoricalAttempts &&
            failure.EffectiveRetryStart.IsActualValue && _warnedAboutLegacyRetryStarts.Add(failure.Id))
        {
            logger.LegacyRetryStartMayBeIncomplete(failure.Partition);
        }
    }

    readonly record struct RetryCompletion(
        EventSequenceNumber LastHandled,
        FailedPartitionId? EpisodeId,
        Guid? DeferralId,
        EventSequenceNumber? RetryStart,
        Guid? RecoveryToken);
}
