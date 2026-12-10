// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences;

/// <summary>
/// Converts stored facts without adding query endpoints to the read model.
/// </summary>
internal static class OccurrenceSnapshotConverters
{
    static readonly TimeSpan _wakeRepeatInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Converts current delivery facts.
    /// </summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <param name="receipts">The receipts.</param>
    /// <returns>The read surface.</returns>
    internal static OccurrenceSnapshot ToSnapshot(Occurrence occurrence, IEnumerable<OccurrenceEffectReceipt> receipts) => new(
        occurrence.Id.Value, occurrence.Trigger.Value, occurrence.Kind, occurrence.Payload, occurrence.SchemaRevision, occurrence.RecordedAt, occurrence.Due, occurrence.State, occurrence.Attempts, occurrence.Epoch, occurrence.Owner, occurrence.LeaseExpiry, occurrence.LastError, occurrence.NextAttempt, occurrence.RetriedBy, occurrence.RetriedAt, receipts);

    /// <summary>
    /// Reads receipts in every effect namespace for application-scoped work.
    /// </summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <param name="store">The store.</param>
    /// <param name="namespace">The optional namespace.</param>
    /// <returns>The status snapshot.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has no receipt storage.</exception>
    internal static async Task<OccurrenceSnapshot> WithReceipts(Occurrence occurrence, IEventStoreStorage store, string? @namespace) =>
        (await WithReceipts([occurrence], store, @namespace)).Single();

    /// <summary>
    /// Reads all effects in view with one indexed receipt query per namespace.
    /// </summary>
    /// <param name="occurrences">The occurrences in view.</param>
    /// <param name="store">The store.</param>
    /// <param name="namespace">The optional namespace.</param>
    /// <returns>The namespace-qualified status snapshots.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has no receipt storage.</exception>
    internal static async Task<IEnumerable<OccurrenceSnapshot>> WithReceipts(IEnumerable<Occurrence> occurrences, IEventStoreStorage store, string? @namespace)
    {
        var inView = occurrences.ToArray();
        if (inView.Length == 0)
        {
            return [];
        }

        var ids = inView.Select(occurrence => occurrence.Id).Distinct().ToArray();
        var namespaces = @namespace is null ? (await store.Namespaces.GetAll()).Select(state => state.Name) : [new Concepts.EventStoreNamespaceName(@namespace)];
        var receipts = new List<(OccurrenceId Occurrence, OccurrenceEffectReceipt Effect)>();
        foreach (var name in namespaces)
        {
            var sequence = store.GetNamespace(name).GetEventSequence(EventSequenceId.Log);
            var receiptStorage = sequence as IEffectReceiptStorage ?? throw new OccurrencesStorageNotSupported();
            receipts.AddRange((await receiptStorage.GetEffectReceiptsForOccurrences(ids)).Select(receipt => (receipt.Lease.OccurrenceId, new OccurrenceEffectReceipt(name.Value, EffectReceiptConverters.ToDetails(receipt)))));
        }

        var byOccurrence = receipts.ToLookup(entry => entry.Occurrence, entry => entry.Effect);
        return inView.Select(occurrence => ToSnapshot(occurrence, byOccurrence[occurrence.Id])).ToArray();
    }

    /// <summary>
    /// Creates a subscription-owned, cross-silo durable status stream.
    /// </summary>
    /// <param name="storage">The kernel storage.</param>
    /// <param name="key">The queue scope.</param>
    /// <param name="options">Whether to emit empty wake signals, and the terminal row limit for snapshot mode.</param>
    /// <param name="clock">The clock, or null for the system clock.</param>
    /// <returns>The observable query subject.</returns>
    internal static ISubject<IEnumerable<OccurrenceSnapshot>> Observe(IStorage storage, OccurrenceQueueKey key, (bool WakeOnly, int? Limit) options, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;

        // Each subscription owns its timer and serializes reads. Disposal stops all further work.
        var source = Observable.Create<IEnumerable<OccurrenceSnapshot>>(async (observer, cancellationToken) =>
        {
            OccurrenceWakeState? previous = null;
            var lastEmit = DateTimeOffset.MinValue;
            while (!cancellationToken.IsCancellationRequested)
            {
                if (options.WakeOnly)
                {
                    var now = clock.GetUtcNow();
                    var state = await key.Storage(storage).GetWakeState(new(key.Trigger), now).WaitAsync(cancellationToken);

                    // Wake on first pass, when the claimable count changes, or when a scheduled instant has been reached.
                    if (previous is null || state != previous || (previous.NextWake is { } due && due <= now) ||
                        (state.Claimable > 0 && now - lastEmit >= _wakeRepeatInterval))
                    {
                        // Claimable work that stays unclaimed (transaction conflict, freed in-flight slot) is re-signalled at a bounded rate.
                        lastEmit = now;
                        observer.OnNext([]);
                    }

                    previous = state;
                    await Task.Delay(TimeSpan.FromSeconds(1), clock, cancellationToken);
                    continue;
                }

                var occurrences = await key.ReadSnapshot(storage, options.Limit).WaitAsync(cancellationToken);
                var snapshots = await WithReceipts(occurrences, storage.GetEventStore(new(key.EventStore)), key.Namespace).WaitAsync(cancellationToken);

                observer.OnNext(snapshots);
                await Task.Delay(TimeSpan.FromSeconds(1), clock, cancellationToken);
            }
        });
        return Subject.Create<IEnumerable<OccurrenceSnapshot>>(Observer.Create<IEnumerable<OccurrenceSnapshot>>(_ => { }), source);
    }
}
