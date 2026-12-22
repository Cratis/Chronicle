// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences;

public partial class EventSequenceStorage
{
    /// <summary>Stands for "a schedule refused the batch" inside AppendBatch; AppendManyWithSchedules reads the reason from the schedules and never returns this.</summary>
    static readonly DuplicateEventSequenceNumber _schedulesRefusedTheBatch = new(EventSequenceNumber.First);

    /// <inheritdoc/>
    public async Task<Result<AppendedWithSchedules, AppendWithSchedulesFailure>> AppendManyWithSchedules(
        IEnumerable<EventToAppendToStorage> events,
        IReadOnlyList<ScheduledAppend> schedules)
    {
        if (scheduledAppends is null)
        {
            throw new InvalidOperationException("This storage was created without the namespace's scheduled appends.");
        }

        IReadOnlyList<ScheduleResult>? results = null;
        IReadOnlyList<string> delivering = [];
        var appended = await AppendBatch(events, false, () =>
        {
            (results, delivering) = scheduledAppends.TryScheduleAll(schedules);
            return results is not null;
        });

        if (appended.TryGetResult(out var committed))
        {
            return Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Success(new(committed, results!));
        }

        return delivering.Count > 0
            ? Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(new SchedulesDelivering(delivering))
            : Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(appended.GetError().AsT0);
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendBatch(
        IEnumerable<EventToAppendToStorage> events,
        bool persistIdentities,
        Func<bool>? commitSchedules = null)
    {
        var (eventsToAppend, causedByPerEvent) = await SnapshotBatch(events);
        var appended = new List<AppendedEvent>();

        lock (_lock)
        {
            if (persistIdentities)
            {
                var identities = eventsToAppend.Where(item => item.Identity is not null).Select(item => item.Identity!.Id).ToArray();
                var receipts = FindPublications(identities);
                if (receipts.Count > 0)
                {
                    return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(new IdentitiesAlreadyDurable(receipts));
                }
                if (identities.Distinct(StringComparer.Ordinal).Count() != identities.Length)
                {
                    throw new EventsNotCommitted(new EventPublicationConflict());
                }
            }
            if (FindDuplicateSequenceNumber(eventsToAppend) is { } duplicate)
            {
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(duplicate);
            }

            var (stored, metadata) = BuildBatch(eventsToAppend, causedByPerEvent, appended);

            // The schedules commit with the events or the events do not commit: a key being delivered refuses both.
            if (commitSchedules is not null && !commitSchedules())
            {
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(_schedulesRefusedTheBatch);
            }

            // Publish only after the entire batch, its acknowledgments and metadata have been built.
            for (var index = 0; index < eventsToAppend.Length; index++)
            {
                var e = eventsToAppend[index];
                _originalCausedByChains[e.SequenceNumber] = (IdentityId[])e.CausedByChain;
                _metadata[e.SequenceNumber] = metadata[index];
                _appendedGenerations[e.SequenceNumber] = e.EventType.Generation.Value;
                _generationHashes[e.SequenceNumber] = (Dictionary<EventTypeGeneration, EventHash>)e.ContentHashes;
                AddEvent(stored[index]);
            }
            if (persistIdentities)
            {
                foreach (var item in eventsToAppend.Where(item => item.Identity is not null))
                {
                    _publications.Add(item.Identity!.Id, (item.Identity.Fingerprint, new EventPublicationReceipt(item.SequenceNumber)));
                }
            }
        }

        return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success(appended);
    }
}
