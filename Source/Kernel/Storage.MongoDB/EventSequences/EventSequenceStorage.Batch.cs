// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

public partial class EventSequenceStorage
{
    /// <summary>Stands for "a schedule refused the batch" inside AppendBatch; AppendManyWithSchedules reads the reason from the schedules and never returns this.</summary>
    static readonly DuplicateEventSequenceNumber _schedulesRefusedTheBatch = new(EventSequenceNumber.First);

    /// <inheritdoc/>
    /// <remarks>
    /// Events and their scheduled appends share a transaction. The event data consistency settings apply to both.
    /// </remarks>
    public async Task<Result<AppendedWithSchedules, AppendWithSchedulesFailure>> AppendManyWithSchedules(
        IEnumerable<EventToAppendToStorage> events,
        IReadOnlyList<ScheduledAppend> schedules)
    {
        if (scheduledAppends is null)
        {
            throw new InvalidOperationException("This storage was created without the namespace's scheduled appends.");
        }

        // Indexes are DDL, which cannot run in the transaction that follows.
        await scheduledAppends.EnsureIndexesCreated();
        var results = new List<ScheduleResult>();
        var delivering = new List<string>();
        var appended = await AppendBatch(
            events,
            false,
            async session =>
            {
                foreach (var schedule in schedules)
                {
                    var result = await scheduledAppends.ScheduleInTransaction(session, schedule);
                    if (result.Outcome == ScheduleOutcome.Delivering)
                    {
                        delivering.Add(schedule.Key);
                    }

                    results.Add(result);
                }

                return delivering.Count == 0;
            },
            () =>
            {
                results.Clear();
                delivering.Clear();
            });

        if (appended.TryGetResult(out var committed))
        {
            return Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Success(new(committed, results));
        }

        return delivering.Count > 0
            ? Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(new SchedulesDelivering(delivering))
            : Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(appended.GetError().AsT0);
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendBatch(
        IEnumerable<EventToAppendToStorage> events,
        bool persistIdentities,
        Func<IClientSessionHandle, Task<bool>>? commitSchedules = null,
        Action? forgetPreviousAttempt = null)
    {
        EventToAppendToStorage[] eventsArray;
        try
        {
            eventsArray = events.Select(@event => @event with
            {
                Occurred = StoredTimestamps.Normalize(@event.Occurred),
                Causation = @event.Causation.Select(StoredTimestamps.Normalize).ToArray(),
                CausedByChain = @event.CausedByChain.ToArray(),
                Tags = @event.Tags.ToArray()
            }).ToArray();
        }
        catch (Exception error)
        {
            throw new EventsNotCommitted(error);
        }
        if (eventsArray.Length == 0)
        {
            return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success([]);
        }

        var started = BatchRetryTimestamp();
        for (var attempt = 1; ; attempt++)
        {
            forgetPreviousAttempt?.Invoke();
            try
            {
                return await AppendBatchOnce(eventsArray, persistIdentities, commitSchedules).ConfigureAwait(false);
            }
            catch (EventsNotCommitted error) when (
                error.InnerException is MongoException cause && IsRetryableTransient(cause) &&
                attempt < EffectReceiptTransactionAttempts && Stopwatch.GetElapsedTime(started, BatchRetryTimestamp()) < _receiptTransactionRetries.Deadline)
            {
                // MongoDB aborted the whole transaction, and the attempt has released its session and admission.
                logger.RetryingTransientBatchTransaction(eventStore, @namespace, eventSequenceId, attempt, EffectReceiptTransactionAttempts, cause);
                await Task.Delay(_receiptTransactionRetries.BackoffFor(attempt)).ConfigureAwait(false);
            }
        }
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendBatchOnce(
        EventToAppendToStorage[] eventsArray,
        bool persistIdentities,
        Func<IClientSessionHandle, Task<bool>>? commitSchedules)
    {
        MongoAdmission admission = default;
        IClientSessionHandle session;
        try
        {
            admission = database.Client.Admit();
            session = await database.Client.StartSessionAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            admission.Dispose();
            throw new EventsNotCommitted(error);
        }
        using var admissionScope = admission;
        using var sessionLifetime = session;
        var writeIssued = false;
        var insertingEvents = false;
        var appendedEvents = new List<AppendedEvent>();

        try
        {
            session.StartTransaction(EventDataConsistency.ResolveTransaction(database.Client.Settings));
            var collection = _collection;
            var eventsToInsert = new List<Event>();

            foreach (var eventToAppend in eventsArray)
            {
                var generationalContent = new Dictionary<string, BsonDocument>();
                foreach (var (generation, content) in eventToAppend.GenerationalContent)
                {
                    var schema = await ResolveSchemaForSerialization(eventToAppend.EventType.Id, generation);
                    generationalContent[generation.ToString()] = SerializeContent(content, schema);
                }

                var hashesForStorage = eventToAppend.ContentHashes.ToDictionary(
                    kvp => kvp.Key.ToString(),
                    kvp => kvp.Value.Value);
                var resolvedSubject = eventToAppend.Subject?.IsSet == true
                    ? eventToAppend.Subject
                    : new Subject(eventToAppend.EventSourceId.Value);

                var @event = new Event(
                    eventToAppend.SequenceNumber,
                    eventToAppend.CorrelationId,
                    eventToAppend.Causation,
                    eventToAppend.CausedByChain,
                    eventToAppend.EventType.Id,
                    eventToAppend.Occurred,
                    eventToAppend.EventSourceType,
                    eventToAppend.EventSourceId,
                    eventToAppend.EventStreamType,
                    eventToAppend.EventStreamId,
                    eventToAppend.Tags.Select(_ => _.Value),
                    generationalContent,
                    hashesForStorage,
                    [],
                    Subject: eventToAppend.Subject?.IsSet == true ? eventToAppend.Subject : null)
                {
                    AppendedGeneration = eventToAppend.EventType.Generation.Value,
                    PublicationId = persistIdentities ? eventToAppend.Identity?.Id : null,
                    PublicationFingerprint = persistIdentities ? eventToAppend.Identity?.Fingerprint : null,
                    NamedTags = eventToAppend.NamedTags.Select(tag => new NamedTagDocument(tag.Name.Value, tag.Value)).ToArray(),
                    EventSource = eventToAppend.EventSource.IsSet ? eventToAppend.EventSource : null,
                    CompensationFor = eventToAppend.CompensationFor
                };

                eventsToInsert.Add(@event);

                var appendedHash = eventToAppend.ContentHashes.TryGetValue(eventToAppend.EventType.Generation, out var contentHash) ? contentHash : EventHash.NotSet;
                appendedEvents.Add(new AppendedEvent(
                    new(
                        eventToAppend.EventType,
                        eventToAppend.EventSourceType,
                        eventToAppend.EventSourceId,
                        eventToAppend.EventStreamType,
                        eventToAppend.EventStreamId,
                        eventToAppend.SequenceNumber,
                        eventToAppend.Occurred,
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
                    },
                    eventToAppend.GenerationalContent[eventToAppend.EventType.Generation])
                {
                    GenerationalContent = generationalContent.ToDictionary(kvp => int.Parse(kvp.Key), kvp => EventContentBson.ToJson(kvp.Value)),
                    GenerationalHashes = eventToAppend.ContentHashes.ToDictionary(_ => (int)_.Key.Value, _ => _.Value)
                });
            }

            logger.AppendingInserting(eventsToInsert.Count, eventSequenceId);
            writeIssued = true;
            insertingEvents = true;
            await collection.InsertManyAsync(session, eventsToInsert).ConfigureAwait(false);
            insertingEvents = false;

            // The schedules join the transaction, so they commit with the events or not at all; a key being delivered aborts both.
            if (commitSchedules is not null && !await commitSchedules(session).ConfigureAwait(false))
            {
                await AbortReceiptTransaction(session).ConfigureAwait(false);
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(_schedulesRefusedTheBatch);
            }

            await session.CommitTransactionAsync().ConfigureAwait(false);
        }
        catch (MongoException error) when (error.HasErrorLabel("UnknownTransactionCommitResult"))
        {
            throw;
        }
        catch (MongoException error) when (persistIdentities && insertingEvents && SequenceNumberCollisions.IsDefinitiveDuplicateKey(error))
        {
            await AbortReceiptTransaction(session).ConfigureAwait(false);
            if (await ClassifyIdentityCollision(eventsArray, SequenceNumberCollisions.IsSequenceNumberCollision(error)) is { } collision)
            {
                return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(collision);
            }
            throw;
        }
        catch (MongoException error) when (insertingEvents && SequenceNumberCollisions.IsSequenceNumberCollision(error))
        {
            return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Failed(await AbortAndResolveNextAvailableSequenceNumber(session).ConfigureAwait(false));
        }
        catch (MongoException error) when (insertingEvents && SequenceNumberCollisions.IsDefinitiveDuplicateKey(error))
        {
            await AbortReceiptTransaction(session).ConfigureAwait(false);
            throw new EventsNotCommitted(error);
        }
        catch (Exception error)
        {
            await AbortReceiptTransaction(session).ConfigureAwait(false);
            throw persistIdentities ? ClassifyIdentityAppendFailure(error, writeIssued) : ClassifyAppendFailure(error, writeIssued);
        }

        // The batch is durable here, so nothing that fails from now on may be classified as not committed and retried.
        logger.AppendingInserted(eventsArray.Length, appendedEvents.Count, eventSequenceId);
        return Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>.Success(appendedEvents);
    }
}
