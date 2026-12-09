// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Occurrences;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Occurrences;

/// <summary>
/// Owns one trigger's active delivery coordination; durable storage remains the authority.
/// </summary>
/// <param name="storage">The infrastructure storage.</param>
/// <param name="options">The delivery policy.</param>
/// <param name="clock">The optional kernel clock.</param>
public class OccurrenceQueue(IStorage storage, IOptions<ChronicleOptions> options, TimeProvider? clock = null) : Grain, IOccurrenceQueue, IRemindable
{
    /// <summary>
    /// The number of snapshots on the default first page.
    /// </summary>
    public const int DefaultPageSize = 100;

    const string WakeReminder = "occurrence-wake";
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    IOccurrencesStorage _occurrences = null!;
    OccurrenceDelivery _delivery = null!;
    TriggerId _trigger = null!;
    bool _wakeInstalled;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var key = JsonSerializer.Deserialize<OccurrenceQueueKey>(this.GetPrimaryKeyString())!;
        _trigger = new(key.Trigger);
        _occurrences = key.Storage(storage);
        _delivery = new(_occurrences, storage.GetEventStore(new(key.EventStore)).TriggerDefinitions, _trigger, options.Value.Occurrences, _clock);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<OccurrenceIngressResult> Record(string idempotencyId, string payload, OccurrenceKind kind)
    {
        // Install the persistent wake before writing: a lost ingress reply must not orphan durable work.
        await EnsureWake();
        return await _delivery.Record(idempotencyId, payload, kind);
    }

    /// <inheritdoc/>
    public async Task<string> Claim(string worker, int leaseSeconds, int max)
    {
        await EnsureWake();
        return JsonSerializer.Serialize(await _delivery.Claim(worker, leaseSeconds, max));
    }

    /// <inheritdoc/>
    public Task<OccurrenceLeaseResult> Renew(string id, long epoch, int leaseSeconds) => _delivery.Renew(new(new(id), epoch), leaseSeconds);

    /// <inheritdoc/>
    public Task<OccurrenceLeaseResult> Complete(string id, long epoch) => _delivery.Complete(new(new(id), epoch));

    /// <inheritdoc/>
    public Task<OccurrenceLeaseResult> Fail(string id, long epoch, string error) => _delivery.Fail(new(new(id), epoch), error);

    /// <inheritdoc/>
    public async Task<bool> Retry(string id, string principal)
    {
        if ((await _occurrences.Get(new(id)))?.Trigger != _trigger)
        {
            return false;
        }

        await EnsureWake();
        return await _occurrences.RetryQuarantined(new(id), principal, _clock.GetUtcNow());
    }

    /// <inheritdoc/>
    public async Task<string?> Get(string id)
    {
        var occurrence = await _occurrences.Get(new(id));
        return occurrence?.Trigger == _trigger ? JsonSerializer.Serialize(occurrence) : null;
    }

    /// <inheritdoc/>
    public Task<string> GetAll() => GetPage(null, DefaultPageSize);

    /// <inheritdoc/>
    public async Task<string> GetPage(string? after, int pageSize) =>
        JsonSerializer.Serialize(await _occurrences.GetPageForTrigger(_trigger, after is null ? null : new(after), Math.Clamp(pageSize, 1, 1000)));

    /// <inheritdoc/>
    public async Task Wake()
    {
        var hasWork = await _occurrences.HasPendingForTrigger(_trigger);
        if (hasWork)
        {
            await EnsureWake();
        }
        else
        {
            _wakeInstalled = false;
            var reminder = await this.GetReminder(WakeReminder);
            if (reminder is not null)
            {
                await this.UnregisterReminder(reminder);
            }
        }
    }

    /// <inheritdoc/>
    public Task ReceiveReminder(string reminderName, TickStatus status) => reminderName == WakeReminder ? Wake() : Task.CompletedTask;

    /// <inheritdoc/>
    public Task Prepare() => EnsureWake();

    async Task EnsureWake()
    {
        if (_wakeInstalled)
        {
            return;
        }

        // The reminder alone is the wake: it brings a deactivated queue back and, finding no pending work, removes
        // itself. A grain timer ticking every second beside it only repeated what the reminder does.
        await this.RegisterOrUpdateReminder(WakeReminder, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _wakeInstalled = true;
    }
}
