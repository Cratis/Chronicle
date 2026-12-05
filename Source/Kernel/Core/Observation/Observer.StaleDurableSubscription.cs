// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    ObserverDurableSubscription? _staleRecord;
    bool _staleRecordSeen;

    /// <summary>
    /// Gets the stale record storage must keep for now: the clear of a record is written only once the time it was last seen is recorded.
    /// </summary>
    ObserverDurableSubscription? StaleRecordToKeep => _staleRecordSeen ? null : _staleRecord;

    /// <summary>
    /// Keeps a stale record in storage until the time the observer was last seen is recorded.
    /// </summary>
    /// <param name="record">The stale record that storage still holds.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A record that names no connected client is dropped, and dropping it starts the clock for removing unseen observers
    /// from the time it is recorded. Were the record cleared while that write failed, the next sweep would find no record and
    /// the old time, and could remove an observer that was seen just now. So the record stays, the activation stays resident,
    /// and every watchdog pass retries the write (see <see cref="SettleStaleRecord"/>) until it is confirmed.
    /// </remarks>
    async Task HoldStaleRecordUntilSeen(ObserverDurableSubscription record)
    {
        _staleRecord = record;
        _staleRecordSeen = await RecordSeenByClient(force: true);
    }

    /// <summary>
    /// Records the time the observer was last seen when that is still owed, and clears the stale record once it is.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task SettleStaleRecord()
    {
        if (_staleRecord is null)
        {
            return;
        }

        if (!_staleRecordSeen)
        {
            _staleRecordSeen = await RecordSeenByClient(force: true);
            if (!_staleRecordSeen)
            {
                return;
            }
        }

        var writes = _persistedStateWrites;
        try
        {
            await WriteStateAsync();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.FailedToRecordLastSeen(ex);
            return;
        }

        if (writes != _persistedStateWrites)
        {
            AbandonStaleRecord();
        }
    }

    void AbandonStaleRecord()
    {
        _staleRecord = null;
        _staleRecordSeen = false;
    }
}
