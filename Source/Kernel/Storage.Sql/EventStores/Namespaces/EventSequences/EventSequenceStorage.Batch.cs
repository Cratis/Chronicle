// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceStorage
{
    /// <summary>The #6157 append profile found COPY cut latency by 76% and allocation by 89% for 100 events.</summary>
    const int PostgreSqlCopyThreshold = 100;

    /// <summary>Stands for "a schedule refused the batch" inside AppendBatch; AppendManyWithSchedules reads the reason from the schedules and never returns this.</summary>
    static readonly DuplicateEventSequenceNumber _schedulesRefusedTheBatch = new(EventSequenceNumber.First);

    static async Task<bool> HasOccupiedSequenceNumber(EventSequenceDbContext context, EventToAppendToStorage[] events)
    {
        const int chunkSize = 1000;
        foreach (var chunk in events.Chunk(chunkSize))
        {
            var sequenceNumbers = chunk.Select(@event => @event.SequenceNumber.Value).ToArray();
            if (await context.Events.AnyAsync(@event => sequenceNumbers.Contains(@event.SequenceNumber)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Appends a batch of events and their named tags atomically.</summary>
    /// <param name="events">The events to append.</param>
    /// <param name="persistIdentities">Whether to persist supplied publication identities.</param>
    /// <param name="commitSchedules">Joins scheduled appends to the events' transaction; the batch then uses SaveChanges instead of COPY.</param>
    /// <param name="cancellationToken">The cancellation token for the write.</param>
    /// <returns>The appended events or the classified collision.</returns>
    /// <exception cref="EventsNotCommitted">The batch failed before dispatch, or the write was definitely refused.</exception>
    internal async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendBatch(
        IEnumerable<EventToAppendToStorage> events,
        bool persistIdentities,
        Func<EventSequenceDbContext, Task<bool>>? commitSchedules = null,
        CancellationToken cancellationToken = default)
    {
        EventToAppendToStorage[] eventsArray;
        try
        {
            eventsArray = events.ToArray();
        }
        catch (Exception error)
        {
            throw new EventsNotCommitted(error);
        }
        if (eventsArray.Length == 0)
        {
            return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success([]);
        }

        var writeIssued = false;
        try
        {
            await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

            // Keep the occupied-slot pre-check on both paths; unique-violation classification covers races after it.
            if (await HasOccupiedSequenceNumber(scope.DbContext, eventsArray))
            {
                // Keyed batches must settle identities before classifying an occupied slot.
                if (persistIdentities && await ClassifyIdentityCollision(eventsArray) is { } collision)
                {
                    return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(collision);
                }
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(new DuplicateEventSequenceNumber(await GetNextAvailableSequenceNumber(scope)));
            }

            var appendedEvents = new List<AppendedEvent>();
            var copyEntries = commitSchedules is null && eventsArray.Length >= PostgreSqlCopyThreshold && scope.DbContext.Database.IsNpgsql()
                ? new List<EventEntry>(eventsArray.Length)
                : null;

            foreach (var eventToAppend in eventsArray)
            {
                // Same precision-cap rationale as the single Append path: keep the value the
                // projection observes equal to what GetForEventSourceIdAndEventTypes returns
                // later. See the comment in Append for details.
                var truncatedOccurred = TruncateToMicrosecond(eventToAppend.Occurred);

                var eventEntry = EventEntryConverter.ToEventEntry(
                    eventToAppend.SequenceNumber,
                    eventToAppend.EventSourceType,
                    eventToAppend.EventSourceId,
                    eventToAppend.EventStreamType,
                    eventToAppend.EventStreamId,
                    eventToAppend.EventType,
                    eventToAppend.CorrelationId,
                    eventToAppend.Causation,
                    eventToAppend.CausedByChain,
                    eventToAppend.Tags,
                    truncatedOccurred,
                    eventToAppend.GenerationalContent,
                    eventToAppend.ContentHashes,
                    eventToAppend.Subject?.IsSet == true ? eventToAppend.Subject : null);
                eventEntry.EventSource = eventToAppend.EventSource.IsSet ? eventToAppend.EventSource.Value : null;
                eventEntry.CompensationFor = eventToAppend.CompensationFor?.Value;
                if (persistIdentities && eventToAppend.Identity is { } identity)
                {
                    eventEntry.PublicationIdentityHash = PublicationIdentityHash(identity.Id);
                    eventEntry.PublicationId = identity.Id;
                    eventEntry.PublicationFingerprint = identity.Fingerprint;
                }

                if (copyEntries is null)
                {
                    scope.DbContext.Events.Add(eventEntry);
                }
                else
                {
                    copyEntries.Add(eventEntry);
                }
                scope.DbContext.NamedTags.AddRange(eventToAppend.NamedTags.Select((tag, position) => NamedTagEntry.From(eventSequenceId.Value, eventToAppend.SequenceNumber.Value, position, tag)));

                var resolvedSubject = eventToAppend.Subject?.IsSet == true
                    ? eventToAppend.Subject
                    : new Subject(eventToAppend.EventSourceId.Value);
                var appendedHash = eventToAppend.ContentHashes.TryGetValue(eventToAppend.EventType.Generation, out var contentHash) ? contentHash : EventHash.NotSet;
                var eventContext = new EventContext(
                    eventToAppend.EventType,
                    eventToAppend.EventSourceType,
                    eventToAppend.EventSourceId,
                    eventToAppend.EventStreamType,
                    eventToAppend.EventStreamId,
                    eventToAppend.SequenceNumber,
                    truncatedOccurred,
                    eventStore,
                    @namespace,
                    eventToAppend.CorrelationId,
                    eventToAppend.Causation,
                    await identityStorage.GetFor(eventToAppend.CausedByChain),
                    eventToAppend.Tags,
                    appendedHash,
                    Subject: resolvedSubject)
                {
                    NamedTags = eventToAppend.NamedTags,
                    EventSource = eventToAppend.EventSource,
                    CompensationFor = eventToAppend.CompensationFor,
                    AppendedGeneration = eventToAppend.EventType.Generation
                };

                appendedEvents.Add(new AppendedEvent(eventContext, eventToAppend.GenerationalContent[eventToAppend.EventType.Generation])
                {
                    GenerationalContent = EventEntryConverter.BuildGenerationalContent(eventToAppend.GenerationalContent),
                    GenerationalHashes = eventToAppend.ContentHashes.ToDictionary(_ => (int)_.Key.Value, _ => _.Value)
                });
            }

            if (commitSchedules is null)
            {
                if (copyEntries is null)
                {
                    writeIssued = true;
                    await scope.DbContext.SaveChangesAsync(cancellationToken);
                }
                else
                {
                    await PostgreSqlEventCopy.WriteBatch(scope.DbContext, copyEntries, () => writeIssued = true, cancellationToken);
                }
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success(appendedEvents);
            }

            // The schedules join the events' transaction, so they commit with the events or not at all; a key being delivered refuses both.
            writeIssued = true;
            await using var transaction = await scope.DbContext.Database.BeginTransactionAsync(cancellationToken);
            if (!await commitSchedules(scope.DbContext))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(_schedulesRefusedTheBatch);
            }

            await scope.DbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(CancellationToken.None);
            return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success(appendedEvents);
        }
        catch (DbUpdateException error) when (persistIdentities && error.IsUniqueViolation())
        {
            // The failed write scope has rolled back; classify in a fresh scope.
            if (await ClassifyIdentityCollision(eventsArray) is { } collision)
            {
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(collision);
            }
            throw;
        }
        catch (DbUpdateException error) when (!persistIdentities && error.IsUniqueViolation())
        {
            var collision = error.IsSequenceNumberUniqueViolation(eventSequenceId.Value);
            if (collision == true || (collision is null && await HasOccupiedSequenceNumber(eventsArray)))
            {
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(new DuplicateEventSequenceNumber((await GetTailSequenceNumber()).Next()));
            }
            logger.FailedToAppendEvent(error, EventSequenceNumber.Unavailable, eventSequenceId);
            throw new EventsNotCommitted(error);
        }
        catch (Exception error) when (persistIdentities && StorageWriteConflicts.IsTransactionConflict(error))
        {
            throw new EventsNotCommitted(error);
        }
        catch (Exception ex)
        {
            logger.FailedToAppendEvent(ex, EventSequenceNumber.Unavailable, eventSequenceId);
            if (!writeIssued) throw new EventsNotCommitted(ex);
            throw;
        }
    }

    async Task<bool> HasOccupiedSequenceNumber(EventToAppendToStorage[] events)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);
        return await HasOccupiedSequenceNumber(scope.DbContext, events);
    }
}
