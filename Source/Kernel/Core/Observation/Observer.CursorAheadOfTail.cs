// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    CursorAheadOfTail? _cursorAheadOfTail;

    /// <summary>
    /// Gets whether the persisted position is ahead of the confirmed tail of the event sequence, which holds delivery in quarantine.
    /// </summary>
    bool HoldsCursorAheadOfTail => _cursorAheadOfTail is not null;

    /// <summary>
    /// Compares the persisted position with the confirmed storage tail and holds the observer when the position is ahead of it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The sequence grain screens the common case. Only storage can confirm, and an unknown tail is never taken as an empty log.
    /// </remarks>
    async Task DetectCursorAheadOfTail()
    {
        var cursor = State.NextEventSequenceNumber;
        if (!_observerExists || IsRetired || _removed || !KeyOwnsDefinition || !cursor.IsActualValue || cursor <= EventSequenceNumber.First)
        {
            return;
        }

        var grainTail = await _eventSequence.GetTailSequenceNumber();
        if (grainTail.IsActualValue && cursor <= grainTail.Next())
        {
            return;
        }

        EventSequenceNumber confirmedTail;
        try
        {
            confirmedTail = await storage
                .GetEventStore(_observerKey.EventStore)
                .GetNamespace(_observerKey.Namespace)
                .GetEventSequence(_observerKey.EventSequenceId)
                .GetTailSequenceNumber();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.CursorAgainstTailUnconfirmed(ex, cursor, _observerId);
            return;
        }

        var expectedNext = confirmedTail == EventSequenceNumber.Unavailable ? EventSequenceNumber.First : confirmedTail.Next();
        if (cursor <= expectedNext)
        {
            return;
        }

        _cursorAheadOfTail = new(cursor, confirmedTail, expectedNext);
        logger.CursorAheadOfConfirmedTail(_observerId, _observerKey.EventSequenceId, cursor, confirmedTail, expectedNext);
    }

    /// <summary>
    /// Moves the position to just after the confirmed tail, as the operator's acknowledgement when clearing the quarantine.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task AcknowledgeCursorAheadOfTail()
    {
        if (_cursorAheadOfTail is not { } hold)
        {
            return;
        }

        logger.CursorAheadOfTailAcknowledged(hold.Cursor, hold.ExpectedNext);
        State = State with
        {
            NextEventSequenceNumber = hold.ExpectedNext,
            TailEventSequenceNumber = hold.ConfirmedTail,
            QuarantineReason = ObserverQuarantineReason.None,
            QuarantineReasonEpisodeId = null
        };
        await WriteStateAsync();
        _cursorAheadOfTail = null;
    }

    void RecordCursorQuarantineReason()
    {
        if (State.RunningState != ObserverRunningState.Quarantined)
        {
            State = State with { QuarantineReason = ObserverQuarantineReason.None, QuarantineReasonEpisodeId = null };
        }
        else if (HoldsCursorAheadOfTail)
        {
            // A legacy quarantine can already be in progress without an episode id.
            if (_quarantineEpisodeId is null)
            {
                _quarantineEpisodeId = Guid.NewGuid();
                ChangeAlertState();
            }

            State = State with
            {
                QuarantineReason = ObserverQuarantineReason.CursorAheadOfTail,
                QuarantineReasonEpisodeId = _quarantineEpisodeId
            };
        }
    }

    sealed record CursorAheadOfTail(EventSequenceNumber Cursor, EventSequenceNumber ConfirmedTail, EventSequenceNumber ExpectedNext);
}
