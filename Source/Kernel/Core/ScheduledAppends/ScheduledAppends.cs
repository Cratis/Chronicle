// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Storage;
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
/// What is accepted and how a schedule is delivered is <see cref="ScheduledAppendsDelivery"/>.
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
    ILogger<ScheduledAppendsDelivery> logger,
    TimeProvider? clock = null) : Grain, IScheduledAppends, IRemindable
{
    const string WakeReminder = "scheduled-appends-wake";
    static readonly TimeSpan _reminderPeriod = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _timerHorizon = TimeSpan.FromMinutes(2);
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    ScheduledAppendsDelivery _delivery = null!;
    IGrainTimer? _timer;
    bool _reminderInstalled;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var key = JsonSerializer.Deserialize<ScheduledAppendsKey>(this.GetPrimaryKeyString())!;
        var eventStore = new EventStoreName(key.EventStore);
        var @namespace = new EventStoreNamespaceName(key.Namespace);
        var eventStoreStorage = storage.GetEventStore(eventStore);
        _delivery = new(
            key.Storage(storage),
            eventStoreStorage.EventTypes,
            schemaCache,
            eventStore,
            jsonSerializerOptions,
            options.Value.ScheduledAppends,
            id => GrainFactory.GetEventSequence(id, eventStore, @namespace),
            logger,
            _clock);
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
        var result = await _delivery.Schedule(eventSequenceId, key, due, @event, causation, causedBy, correlationId);
        await Arm();
        return result;
    }

    /// <inheritdoc/>
    public async Task<CancelScheduledAppendResult> Cancel(string eventSequenceId, string key)
    {
        var result = await _delivery.Cancel(eventSequenceId, key);
        await Arm();
        return result;
    }

    /// <inheritdoc/>
    public async Task Wake()
    {
        await EnsureReminder();
        var delivery = _delivery.Deliver();
        try
        {
            await delivery;
        }
        finally
        {
            try
            {
                // After a failure, let the durable reminder retry rather than immediately firing an overdue timer.
                await Arm(delivery.IsCompletedSuccessfully);
            }
            catch (Exception) when (!delivery.IsCompletedSuccessfully)
            {
                // A second storage failure while rearming must not hide the delivery failure.
            }
        }
    }

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (reminderName != WakeReminder)
        {
            return;
        }

        await _delivery.Purge();
        await Wake();
    }

    async Task Arm(bool armTimer = true)
    {
        var next = await _delivery.GetNextDue();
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
        if (armTimer && delay <= _timerHorizon)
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
