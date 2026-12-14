// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends;

/// <summary>
/// Converts scheduled appends to and from their documents. Instants are stored as UTC ticks, so they sort and compare as numbers.
/// </summary>
static class ScheduledAppendDocuments
{
    /// <summary>
    /// Gets the document identity of a key in an event sequence.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <returns>The identity.</returns>
    internal static string Id(string eventSequenceId, string key) => $"{eventSequenceId}\u001f{key}";

    /// <summary>
    /// Converts a schedule to its document.
    /// </summary>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The document.</returns>
    internal static BsonDocument From(ScheduledAppend schedule) => new()
    {
        { "_id", Id(schedule.EventSequenceId, schedule.Key) },
        { "eventSequenceId", schedule.EventSequenceId },
        { "key", schedule.Key },
        { "revision", schedule.Revision },
        { "eventSourceId", schedule.EventSourceId },
        { "eventType", schedule.EventType },
        { "due", schedule.Due.UtcTicks },
        { "payload", schedule.Payload },
        { "fingerprint", schedule.Fingerprint },
        { "state", (int)schedule.State },
        { "scheduledAt", schedule.ScheduledAt.UtcTicks },
        { "attempts", schedule.Attempts },
        { "nextAttempt", Ticks(schedule.NextAttempt) },
        { "leaseExpiry", Ticks(schedule.LeaseExpiry) },
        { "endedAt", Ticks(schedule.EndedAt) },
        { "sequenceNumber", schedule.SequenceNumber is { } number ? (BsonValue)(long)number : BsonNull.Value },
        { "lastError", schedule.LastError is { } error ? error : BsonNull.Value }
    };

    /// <summary>
    /// Converts a document to its schedule.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The schedule.</returns>
    internal static ScheduledAppend To(BsonDocument document) => new(
        document["eventSequenceId"].AsString,
        document["key"].AsString,
        document["revision"].ToInt64(),
        document["eventSourceId"].AsString,
        document["eventType"].AsString,
        Instant(document["due"])!.Value,
        document["payload"].AsString,
        document["fingerprint"].AsString,
        (ScheduledAppendState)document["state"].ToInt32(),
        Instant(document["scheduledAt"])!.Value,
        document["attempts"].ToInt32(),
        Instant(document["nextAttempt"]),
        Instant(document["leaseExpiry"]),
        Instant(document["endedAt"]),
        document["sequenceNumber"].IsBsonNull ? null : (ulong)document["sequenceNumber"].ToInt64(),
        document["lastError"].IsBsonNull ? null : document["lastError"].AsString);

    /// <summary>
    /// Converts an instant to the ticks that are stored, or null.
    /// </summary>
    /// <param name="instant">The instant.</param>
    /// <returns>The value.</returns>
    internal static BsonValue Ticks(DateTimeOffset? instant) => instant is { } value ? value.UtcTicks : BsonNull.Value;

    static DateTimeOffset? Instant(BsonValue value) => value.IsBsonNull ? null : new DateTimeOffset(value.ToInt64(), TimeSpan.Zero);
}
