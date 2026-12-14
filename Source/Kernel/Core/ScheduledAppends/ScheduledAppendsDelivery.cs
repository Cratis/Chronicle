// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// The policy of the scheduled appends of one namespace: what is accepted, how a due schedule is delivered, and when a refused one
/// is tried again. The grain wraps it with the reminder and timer that keep it durable; the test support wraps it with a scenario clock.
/// </summary>
/// <remarks>
/// A delivery claims the schedule, appends the event with an idempotency key made of the schedule key and revision, and records
/// the sequence number it got. A claim that is never finished expires and is taken again; the idempotent append makes that safe.
/// </remarks>
/// <param name="schedules">The storage of the namespace's scheduled appends.</param>
/// <param name="eventTypes">The event types of the event store.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="eventStore">The event store.</param>
/// <param name="jsonSerializerOptions">The serializer options of the kernel, with the concept converters.</param>
/// <param name="settings">The delivery settings.</param>
/// <param name="eventSequenceFor">Resolves the event sequence an event is appended to.</param>
/// <param name="logger">The logger.</param>
/// <param name="clock">The clock.</param>
public class ScheduledAppendsDelivery(
    IScheduledAppendsStorage schedules,
    IEventTypesStorage eventTypes,
    IEventTypeSchemaCache schemaCache,
    EventStoreName eventStore,
    JsonSerializerOptions jsonSerializerOptions,
    ScheduledAppendsOptions settings,
    Func<EventSequenceId, IEventSequence> eventSequenceFor,
    ILogger<ScheduledAppendsDelivery> logger,
    TimeProvider clock)
{
    /// <summary>
    /// The causation type of an event that was appended by a schedule.
    /// </summary>
    public static readonly CausationType CausationType = new("ScheduledAppend");

    /// <summary>
    /// The longest key accepted, so the idempotency key made of it stays within its limit.
    /// </summary>
    const int MaxKeyLength = 256;

    /// <summary>
    /// Schedules an append, replacing a pending schedule of the same key.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence the event is appended to.</param>
    /// <param name="key">The caller's key, unique in the event sequence.</param>
    /// <param name="due">When the event is appended.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="causation">The causation chain of the request.</param>
    /// <param name="causedBy">The identity scheduling the append, which the event is appended as.</param>
    /// <param name="correlationId">The correlation of the request.</param>
    /// <returns>The outcome.</returns>
    public async Task<ScheduleAppendResult> Schedule(
        string eventSequenceId,
        string key,
        DateTimeOffset due,
        EventToAppend @event,
        IEnumerable<Causation> causation,
        Identity causedBy,
        CorrelationId correlationId)
    {
        var errors = Validate(eventSequenceId, key);
        if (errors.Count == 0)
        {
            errors.AddRange(await ValidateEvent(@event));
        }

        if (errors.Count > 0)
        {
            return ScheduleAppendResult.Rejected(errors);
        }

        var payload = JsonSerializer.Serialize(new ScheduledAppendPayload(@event, causation, causedBy, correlationId), jsonSerializerOptions);
        var schedule = new ScheduledAppend(
            eventSequenceId,
            key,
            0,
            @event.EventSourceId.Value,
            @event.EventType.ToString(),
            due,
            payload,
            Fingerprint(due, @event),
            ScheduledAppendState.Pending,
            clock.GetUtcNow());

        var result = await schedules.Schedule(schedule);
        return ScheduleAppendResult.Of(
            result.Outcome switch
            {
                ScheduleOutcome.Scheduled => ScheduleAppendStatus.Scheduled,
                ScheduleOutcome.AlreadyScheduled => ScheduleAppendStatus.AlreadyScheduled,
                _ => ScheduleAppendStatus.Delivering
            },
            result.Revision);
    }

    /// <summary>
    /// Cancels a pending schedule.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <returns>The outcome.</returns>
    public async Task<CancelScheduledAppendResult> Cancel(string eventSequenceId, string key)
    {
        var result = await schedules.Cancel(eventSequenceId, key, clock.GetUtcNow());
        return new(result.Outcome switch
        {
            CancelOutcome.Cancelled => CancelScheduledAppendStatus.Cancelled,
            CancelOutcome.NotFound => CancelScheduledAppendStatus.NotFound,
            _ => result.State switch
            {
                ScheduledAppendState.Delivered => CancelScheduledAppendStatus.Delivered,
                ScheduledAppendState.Delivering => CancelScheduledAppendStatus.Delivering,
                ScheduledAppendState.Failed => CancelScheduledAppendStatus.Failed,
                _ => CancelScheduledAppendStatus.AlreadyCancelled
            }
        });
    }

    /// <summary>
    /// Delivers every schedule that is due, repeating while there are full batches.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task Deliver()
    {
        IEnumerable<ScheduledAppend> due;
        do
        {
            var now = clock.GetUtcNow();
            due = await schedules.GetDue(now, settings.BatchSize);
            foreach (var schedule in due)
            {
                if (await schedules.TryClaim(schedule, now, now.AddSeconds(settings.LeaseSeconds)))
                {
                    await DeliverClaimed(schedule);
                }
            }
        }
        while (due.Count() >= settings.BatchSize);
    }

    /// <summary>
    /// Gets when the next delivery is due.
    /// </summary>
    /// <returns>The instant, or null when nothing is outstanding.</returns>
    public Task<DateTimeOffset?> GetNextDue() => schedules.GetNextDue();

    /// <summary>
    /// Removes the schedules that ended before the retention period.
    /// </summary>
    /// <returns>The number removed.</returns>
    public Task<int> Purge() => schedules.Purge(clock.GetUtcNow().AddDays(-settings.RetentionDays));

    static string Fingerprint(DateTimeOffset due, EventToAppend @event)
    {
        var content = $"{due.UtcTicks}\n{@event.EventSourceType.Value}\n{@event.EventSourceId.Value}\n{@event.eventStreamType.Value}\n{@event.eventStreamId.Value}\n{@event.EventType}\n{@event.Occurred?.UtcTicks}\n{@event.Subject?.Value}\n{@event.EventSource?.Value}\n{string.Join(',', @event.Tags.Select(_ => _.Value))}\n{string.Join(',', @event.NamedTags.Select(_ => $"{_.Name.Value}={_.Value}"))}\n{@event.Content.ToJsonString()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    static List<string> Validate(string eventSequenceId, string key)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(eventSequenceId))
        {
            errors.Add("The event sequence is required.");
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            errors.Add("The key is required.");
        }
        else if (key.Length > MaxKeyLength)
        {
            errors.Add($"The key can be at most {MaxKeyLength} characters.");
        }

        return errors;
    }

    static string Describe(IdempotentAppendResult result)
    {
        var append = result.Result;
        var reasons = append.ConstraintViolations.Select(_ => _.Message.Value)
            .Concat(append.Errors.Select(_ => _.ToString()))
            .Concat(result.Conflicts.Select(_ => $"idempotency conflict: {_.Reason}"));
        if (append.ConcurrencyViolation is not null)
        {
            reasons = reasons.Append("a concurrency violation");
        }

        return string.Join("; ", reasons);
    }

    async Task<IEnumerable<string>> ValidateEvent(EventToAppend @event)
    {
        if (!await eventTypes.HasFor(@event.EventType.Id, @event.EventType.Generation))
        {
            return [$"The event type '{@event.EventType}' is not registered."];
        }

        var eventSchema = await eventTypes.GetFor(@event.EventType.Id, @event.EventType.Generation);
        var schemaErrors = eventSchema.Schema.Validate(@event.Content);
        if (schemaErrors.Count > 0)
        {
            return schemaErrors.Select(_ => _.ToString()).ToArray();
        }

        var protectionSchema = await schemaCache.GetProtectionSchemaFor(eventStore, @event.EventType.Id, @event.EventType.Generation, eventSchema.Schema);
        if (protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Compliance) || protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Security))
        {
            return [$"The event type '{@event.EventType}' carries personal or protected data, which cannot be held unprotected until it is due."];
        }

        return [];
    }

    async Task DeliverClaimed(ScheduledAppend schedule)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<ScheduledAppendPayload>(schedule.Payload, jsonSerializerOptions)!;
            var now = clock.GetUtcNow();
            var @event = payload.Event with { Occurred = payload.Event.Occurred ?? schedule.Due };
            var causation = payload.Causation.Append(new Causation(
                now,
                CausationType,
                new Dictionary<string, string>
                {
                    ["key"] = schedule.Key,
                    ["revision"] = schedule.Revision.ToString(),
                    ["due"] = schedule.Due.ToString("O")
                }));
            var sequence = eventSequenceFor(new EventSequenceId(schedule.EventSequenceId));
            var result = await sequence.AppendWithIdempotencyKey(
                @event,
                new IdempotencyKey($"scheduled-append:{schedule.Key}:{schedule.Revision}"),
                payload.CorrelationId,
                causation,
                payload.CausedBy,
                ConcurrencyScope.None);

            if (result.IsSuccess)
            {
                await schedules.MarkDelivered(schedule.EventSequenceId, schedule.Key, schedule.Revision, result.Result.SequenceNumber.Value, clock.GetUtcNow());
                return;
            }

            await Refuse(schedule, Describe(result));
        }
        catch (Exception exception)
        {
            logger.DeliveryFailed(exception, schedule.EventSequenceId, schedule.Key, schedule.Revision);
            await Refuse(schedule, exception.Message);
        }
    }

    async Task Refuse(ScheduledAppend schedule, string error)
    {
        var now = clock.GetUtcNow();
        var attempts = schedule.Attempts + 1;
        DateTimeOffset? next = null;
        if (attempts < settings.MaxAttempts)
        {
            var seconds = Math.Min(settings.MaximumBackoffDelay, settings.BackoffDelay * Math.Pow(settings.ExponentialBackoffDelayFactor, attempts - 1));
            next = now.AddSeconds(seconds);
        }
        else
        {
            logger.DeliveryGaveUp(schedule.EventSequenceId, schedule.Key, schedule.Revision, error);
        }

        await schedules.RecordRefusal(schedule.EventSequenceId, schedule.Key, schedule.Revision, error, next, now);
    }
}
