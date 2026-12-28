// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Tracks which events a partition job delivered in this activation.
/// </content>
public partial class Observer
{
    const ulong PartitionProgressReadLimit = 256;
    const int PartitionProgressEntryLimit = 256;

    readonly Dictionary<Key, PartitionReadStart> _partitionReadStarts = [];
    readonly Dictionary<Key, PartitionReadRange> _partitionReadRanges = [];
    ulong _partitionProgressRun;
    ulong _partitionProgressInvalidations;

    void ForgetPartitionProgress()
    {
        _partitionProgressRun++;
        _partitionReadStarts.Clear();
        _partitionReadRanges.Clear();
    }

    void ForgetPartitionProgress(Key partition)
    {
        _partitionProgressInvalidations++;
        _partitionReadStarts.Remove(partition);
        _partitionReadRanges.Remove(partition);
    }

    PartitionReadStart ReadStart(EventSequenceNumber start, ObserverReaderScope scope) =>
        new(start, scope, _subscription, _partitionProgressRun, State.SubscribesToAllEvents);

    bool IsPartitionProgressRun(ObserverSubscription subscription, ulong run) =>
        ReferenceEquals(subscription, _subscription) && run == _partitionProgressRun &&
        !IsRetired && !_removed && State.RunningState != ObserverRunningState.Replaying;

    bool IsCurrentReadStart(PartitionReadStart start)
    {
        var scope = ReaderScope;
        return IsPartitionProgressRun(start.Subscription, start.Run) && State.SubscribesToAllEvents == start.AllEvents &&
            start.Scope.IsWildcard == scope.IsWildcard && EventTypeSet.From(start.Scope.EventTypes).Equals(EventTypeSet.From(scope.EventTypes)) &&
            (scope.IsWildcard || SubscribedEventTypeIds().SetEquals(scope.EventTypes.Select(_ => _.Id)));
    }

    void RememberPartitionReadStart(Key partition, PartitionReadStart start)
    {
        if (_partitionReadStarts.Count >= PartitionProgressEntryLimit) _partitionReadStarts.Clear();
        _partitionReadStarts[partition] = start;
    }

    PartitionReadStart? TakePartitionReadStart(Key partition, Func<PartitionReadStart, bool> matches)
    {
        if (!_partitionReadStarts.TryGetValue(partition, out var start) || !matches(start)) return null;
        _partitionReadStarts.Remove(partition);
        return IsCurrentReadStart(start) ? start : null;
    }

    void RememberPartitionReadRange(Key partition, PartitionReadStart? start, EventSequenceNumber end)
    {
        if (start?.Position.IsActualValue != true || end < start.Position || end < State.NextEventSequenceNumber || !IsCurrentReadStart(start)) return;
        var first = start.Position;
        if (_partitionReadRanges.TryGetValue(partition, out var old) && IsCurrentReadStart(old.Start) &&
            first <= old.End.Next() && old.Start.Position <= end.Next())
        {
            if (old.Start.Position < first) first = old.Start.Position;
            if (old.End > end) end = old.End;
        }
        else
        {
            if (old is not null) _partitionProgressInvalidations++;
            if (_partitionReadRanges.Count >= PartitionProgressEntryLimit)
            {
                _partitionReadRanges.Clear();
                _partitionProgressInvalidations++;
            }
        }

        _partitionReadRanges[partition] = new(start with { Position = first }, end);
    }

    bool WasDeliveredByPartitionJob(Key partition, AppendedEvent @event)
    {
        if (!_partitionReadRanges.TryGetValue(partition, out var range)) return false;
        if (range.End < State.NextEventSequenceNumber && _pageFloor is null)
        {
            _partitionReadRanges.Remove(partition);
            return false;
        }

        return IsCurrentReadStart(range.Start) && @event.Context.SequenceNumber >= range.Start.Position &&
            @event.Context.SequenceNumber <= range.End && @event.Context.EventType.Id != GlobalEventTypes.Redaction &&
            IsOfInterest(range.Start.Subscription, range.Start.AllEvents, @event);
    }

    void RecordPartitionResult(Key partition, EventSequenceNumber lastHandled, PartitionReadStart? start = null)
    {
        SettleDiscardNotice(partition, start?.Position, lastHandled);
        CompleteHeldBackDelivery(partition, lastHandled);
        if (RecordLastHandledEvent(lastHandled)) RememberPartitionReadRange(partition, start, lastHandled);
    }

    async Task<bool> AdvanceThroughPartitionResults(Key partition, EventSequenceNumber lastHandled)
    {
        var before = State.NextEventSequenceNumber;
        var subscription = _subscription;
        var run = _partitionProgressRun;
        var invalidations = _partitionProgressInvalidations;
        var allEvents = State.SubscribesToAllEvents;

        // Without a subscription nothing says which events matter, so no event read here could be ruled out.
        if (!subscription.IsSubscribed) return false;
        if (!before.IsActualValue || !lastHandled.IsActualValue || lastHandled < before || !IsPartitionProgressRun(subscription, run)) return false;

        var end = new EventSequenceNumber(before.Value + Math.Min(lastHandled.Value - before.Value, PartitionProgressReadLimit - 1));
        var next = end.Next();
        try
        {
            var sequence = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).GetEventSequence(_observerKey.EventSequenceId);
            using var cursor = await sequence.GetRange(before, end);
            while (await cursor.MoveNext())
            {
                if (!CanUseRead()) return false;
                foreach (var @event in cursor.Current)
                {
                    if (@event.Context.EventType.Id != GlobalEventTypes.Redaction && !IsOfInterest(subscription, allEvents, @event)) continue;
                    Key eventPartition = @event.Context.EventSourceId;
                    if (!Failures.IsFailed(eventPartition) && WasDeliveredByPartitionJob(eventPartition, @event)) continue;

                    next = @event.Context.SequenceNumber;
                    break;
                }

                if (next <= end) break;
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            return false;
        }

        if (!CanUseRead()) return false;
        next = CursorBeforePending(partition, next, before);
        if (next <= before) return false;

        State = State with { NextEventSequenceNumber = next };
        RecordedHandlingState();
        Skips.Advanced(partition, before, next);
        return true;

        bool CanUseRead() => !IsCheckingTerminalCatchUp && State.NextEventSequenceNumber == before && State.SubscribesToAllEvents == allEvents &&
            invalidations == _partitionProgressInvalidations && IsPartitionProgressRun(subscription, run);
    }

    sealed record PartitionReadStart(
        EventSequenceNumber Position,
        ObserverReaderScope Scope,
        ObserverSubscription Subscription,
        ulong Run,
        bool AllEvents)
    {
        public RetryFailedPartitionRequest? Retry { get; init; }
        public ulong? CatchUpEpoch { get; init; }
        public JobId Replay { get; init; } = JobId.NotSet;
    }

    sealed record PartitionReadRange(PartitionReadStart Start, EventSequenceNumber End);
}
