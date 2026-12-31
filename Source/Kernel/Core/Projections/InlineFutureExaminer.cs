// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Decides what may happen to the content a future holds. It only reads, and it throws when anything it needs cannot be read.
/// </summary>
/// <param name="storage">The storage of the namespace the projection runs in.</param>
/// <param name="encryptionKeys">Gets the storage that records erasures.</param>
/// <param name="key">The identity of the futures.</param>
internal sealed class InlineFutureExaminer(IEventStoreNamespaceStorage storage, Func<IEncryptionKeyStorage> encryptionKeys, ProjectionFuturesKey key)
{
    /// <summary>Examines a future that holds its content.</summary>
    /// <param name="future">The future to examine.</param>
    /// <param name="current">The event sequence the projection reads now, used when the future does not know its own.</param>
    /// <returns>The examination, or null when the future is no longer stored.</returns>
    internal async Task<InlineFutureExamination?> Examine(ProjectionFuture future, EventSequenceId current)
    {
        var expected = future.Event.Context;
        var sequenceId = future.EventSequenceId ?? current;
        var stored = await new ProjectionFutureHydrator(storage.GetEventSequence(sequenceId)).ReadStoredEvent(expected.SequenceNumber);

        // The projection can have moved to another sequence, where the same number is an event from another source.
        if (stored is null || stored.Context.EventSourceId != expected.EventSourceId)
        {
            return await ExamineSubject(future.Id);
        }

        // A redaction keeps the event source and changes the event type, so it has to be recognized before the types are compared.
        if (stored.Context.EventType.Id == GlobalEventTypes.Redaction)
        {
            if (future.EventSequenceId is not null || ProjectionFutureCopies.IsRedactionOf(stored, expected.EventType.Id))
            {
                return new(InlineFutureOutcome.Redacted);
            }

            // Without a known event sequence, the redacted event can be another event from the same source. Only the redaction can tell.
            return ProjectionFutureCopies.GetRedactedEventType(stored) is null
                ? new(InlineFutureOutcome.PossiblyRedacted, Reason: ParkReason.EventNotFound)
                : await ExamineSubject(future.Id);
        }

        return stored.Context.EventType.Id == expected.EventType.Id
            ? new(InlineFutureOutcome.Verified, ProjectionFutureReference.From(future, sequenceId))
            : await ExamineSubject(future.Id);
    }

    /// <summary>Examines whose data a stored future holds, without reading its event.</summary>
    /// <param name="futureId">The future to examine.</param>
    /// <returns>The examination, or null when the future is no longer stored.</returns>
    internal async Task<InlineFutureExamination?> ExamineSubject(ProjectionFutureId futureId)
    {
        var owner = await storage.ProjectionFutures.GetStoredSubject(key.ProjectionId, futureId);
        if (owner is null)
        {
            return null;
        }

        var identifier = owner.Subject?.Value ?? owner.EventSourceId?.Value;
        if (identifier is null)
        {
            return new(InlineFutureOutcome.Unverified, Reason: ParkReason.SubjectUnknown);
        }

        // This lookup throws when any key store cannot answer. A lookup that answers null in that case would read as "not erased".
        var erasure = await ReleaseKeys.GetErasureForRelease(encryptionKeys(), key.EventStore, key.Namespace, new EncryptionKeyIdentifier(identifier));
        if (erasure is not null)
        {
            return new(InlineFutureOutcome.Erased, Reason: ParkReason.SubjectErased);
        }

        return new(InlineFutureOutcome.Unverified, Reason: owner.Subject is null ? ParkReason.SubjectUnknown : ParkReason.ReferenceNotEstablished);
    }
}
