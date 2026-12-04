// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    bool _destinationVerified;

    static bool IsBuiltInId(string eventSequenceId) =>
        string.Equals(eventSequenceId, EventSequenceId.Log.Value, StringComparison.Ordinal) ||
        string.Equals(eventSequenceId, EventSequenceId.System.Value, StringComparison.Ordinal) ||
        string.Equals(eventSequenceId, EventSequenceId.Outbox.Value, StringComparison.Ordinal) ||
        string.Equals(eventSequenceId, EventSequenceId.Inbox.Value, StringComparison.Ordinal) ||
        eventSequenceId.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Checks that the event sequence may be written to, asking the storage provider whether the identifier shares storage with a built-in event sequence.
    /// </summary>
    /// <returns>True when writes may proceed; false when they are refused.</returns>
    /// <remarks>
    /// Built-in identifiers are never asked. For any other identifier only a positive answer is remembered; a failed or
    /// uninterpretable answer refuses this write and is asked again on the next one. A match refuses every write
    /// for the rest of the activation.
    /// </remarks>
    async Task<bool> MayWriteAsync()
    {
        if (!_mayWriteSequence) return false;
        if (_destinationVerified) return true;
        if (IsBuiltInId(_eventSequenceId.Value))
        {
            _destinationVerified = true;
            return true;
        }

        EventSequenceId? destination;
        try
        {
            destination = await reservedEventSequenceIds.WellKnownDestinationOf(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId);
            if (destination is null)
            {
                await EventSequenceStorage.EnsureIndexes();
            }
        }
        catch (Exception ex)
        {
            logger.FailedResolvingReservedDestination(ex, _eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId);
            return false;
        }

        if (destination is not null)
        {
            _mayWriteSequence = false;
            logger.RefusedReservedDestination(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, destination);
            return false;
        }

        _destinationVerified = true;
        return true;
    }
}
