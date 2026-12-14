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
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Stores the scheduled appends of one namespace and appends each when it is due.
/// </summary>
/// <remarks>
/// <para>
/// Storage is the authority; the grain keeps no state. An Orleans reminder keeps it durable: it exists while anything is
/// outstanding, so a restart or a moved activation resumes delivery within the reminder period. While the grain is active a
/// grain timer fires at the next due instant when that is near, so delivery is not limited to the reminder's granularity.
/// </para>
/// <para>
/// A delivery claims the schedule, appends the event with an idempotency key made of the schedule key and revision, and records
/// the sequence number it got. A claim that is never finished expires and is taken again; the idempotent append makes that safe.
/// </para>
/// </remarks>
/// <param name="storage">The kernel storage.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="jsonSerializerOptions">The serializer options of the kernel, with the concept converters.</param>
/// <param name="options">The kernel options.</param>
/// <param name="logger">The logger.</param>
/// <param name="clock">The optional kernel clock.</param>
public class ScheduledAppends(
    IStorage storage,
    IEventTypeSchemaCache schemaCache,
    JsonSerializerOptions jsonSerializerOptions,
    IOptions<ChronicleOptions> options,
    ILogger<ScheduledAppends> logger,
    TimeProvider? clock = null) : Grain, IScheduledAppends, IRemindable
{
    /// <summary>
    /// The causation type of an event that was appended by a schedule.
    /// </summary>
    public static readonly CausationType CausationType = new("ScheduledAppend");

    /// <summary>
    /// The longest key accepted, so the idempotency key made of it stays within its limit.
    /// </summary>
    const int MaxKeyLength = 256;
    const string WakeReminder = "scheduled-appends-wake";
    static readonly TimeSpan _reminderPeriod = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _timerHorizon = TimeSpan.FromMinutes(2);
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    EventStoreName _eventStore = null!;
    EventStoreNamespaceName _namespace = null!;
    IScheduledAppendsStorage _schedules = null!;
    IGrainTimer? _timer;
    bool _reminderInstalled;

    ScheduledAppendsOptions Settings => options.Value.ScheduledAppends;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var key = JsonSerializer.Deserialize<ScheduledAppendsKey>(this.GetPrimaryKeyString())!;
        _eventStore = new(key.EventStore);
        _namespace = new(key.Namespace);
        _schedules = key.Storage(storage);
        await Arm();
    }

    /// <inheritdoc/>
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
            _clock.GetUtcNow());

        var result = await _schedules.Schedule(schedule);
        await Arm();
        return ScheduleAppendResult.Of(
            result.Outcome switch
            {
                ScheduleOutcome.Scheduled => ScheduleAppendStatus.Scheduled,
                ScheduleOutcome.AlreadyScheduled => ScheduleAppendStatus.AlreadyScheduled,
                _ => ScheduleAppendStatus.Delivering
            },
            result.Revision);
    }

    /// <inheritdoc/>
    public async Task<CancelScheduledAppendResult> Cancel(string eventSequenceId, string key)
    {
        var result = await _schedules.Cancel(eventSequenceId, key, _clock.GetUtcNow());
        await Arm();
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

    /// <inheritdoc/>
    public async Task Wake()
    {
        await Deliver();
        await Arm();
    }

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (reminderName != WakeReminder)
        {
            return;
        }

        await _schedules.Purge(_clock.GetUtcNow().AddDays(-Settings.RetentionDays));
        await Wake();
    }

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
        var eventTypes = storage.GetEventStore(_eventStore).EventTypes;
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

        var protectionSchema = await schemaCache.GetProtectionSchemaFor(_eventStore, @event.EventType.Id, @event.EventType.Generation, eventSchema.Schema);
        if (protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Compliance) || protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Security))
        {
            return [$"The event type '{@event.EventType}' carries personal or protected data, which cannot be held unprotected until it is due."];
        }

        return [];
    }

    async Task Deliver()
    {
        var settings = Settings;
        IEnumerable<ScheduledAppend> due;
        do
        {
            var now = _clock.GetUtcNow();
            due = await _schedules.GetDue(now, settings.BatchSize);
            foreach (var schedule in due)
            {
                if (await _schedules.TryClaim(schedule, now, now.AddSeconds(settings.LeaseSeconds)))
                {
                    await DeliverClaimed(schedule);
                }
            }
        }
        while (due.Count() >= settings.BatchSize);
    }

    async Task DeliverClaimed(ScheduledAppend schedule)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<ScheduledAppendPayload>(schedule.Payload, jsonSerializerOptions)!;
            var now = _clock.GetUtcNow();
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
            var sequence = GrainFactory.GetEventSequence(new EventSequenceId(schedule.EventSequenceId), _eventStore, _namespace);
            var result = await sequence.AppendWithIdempotencyKey(
                @event,
                new IdempotencyKey($"scheduled-append:{schedule.Key}:{schedule.Revision}"),
                payload.CorrelationId,
                causation,
                payload.CausedBy,
                ConcurrencyScope.None);

            if (result.IsSuccess)
            {
                await _schedules.MarkDelivered(schedule.EventSequenceId, schedule.Key, schedule.Revision, result.Result.SequenceNumber.Value, _clock.GetUtcNow());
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
        var settings = Settings;
        var now = _clock.GetUtcNow();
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

        await _schedules.RecordRefusal(schedule.EventSequenceId, schedule.Key, schedule.Revision, error, next, now);
    }

    async Task Arm()
    {
        var next = await _schedules.GetNextDue();
        if (next is null)
        {
            DisposeTimer();
            await RemoveReminder();
            return;
        }

        await EnsureReminder();
        var delay = next.Value - _clock.GetUtcNow();
        if (delay < TimeSpan.Zero)
        {
            delay = TimeSpan.Zero;
        }

        DisposeTimer();
        if (delay <= _timerHorizon)
        {
            _timer = this.RegisterGrainTimer(
                async _ =>
                {
                    DisposeTimer();
                    await Wake();
                },
                new GrainTimerCreationOptions
                {
                    DueTime = delay,
                    Period = Timeout.InfiniteTimeSpan,
                    KeepAlive = true
                });
        }
    }

    async Task EnsureReminder()
    {
        if (_reminderInstalled)
        {
            return;
        }

        await this.RegisterOrUpdateReminder(WakeReminder, _reminderPeriod, _reminderPeriod);
        _reminderInstalled = true;
    }

    async Task RemoveReminder()
    {
        _reminderInstalled = false;
        var reminder = await this.GetReminder(WakeReminder);
        if (reminder is not null)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    void DisposeTimer()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
