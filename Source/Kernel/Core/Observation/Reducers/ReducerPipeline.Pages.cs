// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <content>
/// Partial for reducing a page of partitions in one delivery.
/// </content>
/// <remarks>
/// The sink is one shared instance per read model and namespace, and its bulk window is shared with everything writing
/// through it: a write made while a window is open is buffered, and only becomes durable when the window is flushed. A page
/// therefore never opens, flushes or closes a window. Where the sink can, it reads and writes the page's partitions without
/// one (<see cref="ISinkPages"/>), so every write is durable, or reported as failed, when the page returns. A sink without
/// that capability is written one partition at a time. A window someone else opened - a replay holds one for its whole
/// walk - is joined, exactly as a single partition's writes join it.
/// </remarks>
public partial class ReducerPipeline
{
    static readonly IReadOnlyDictionary<Key, ReducerSubscriberResult> _noResults = new Dictionary<Key, ReducerSubscriberResult>();

    /// <inheritdoc/>
    public async Task<ReducerPageOutcome> ReducePage(IReadOnlyList<ReducerContext> contexts, ReducerPageDelegate reducer, bool createNotification = true)
    {
        if (contexts.Count == 0)
        {
            return new(_noResults, new Dictionary<Key, ReadModelChangeNotification>(), []);
        }

        await EnsureProvenance();
        var keys = contexts.Select(_ => _.Key).ToArray();
        using var memoryTicket = memoryGate is null ? ReducerMemoryTicket.None : await memoryGate.EnterPage(_memoryScope, keys);

        var partitions = new List<PagePartition>(contexts.Count);
        try
        {
            // Every partition begins its event, also outside a bulk window: one can open while the client reduces the page.
            foreach (var context in contexts)
            {
                partitions.Add(new(context, await BeginEvent(context)));
            }

            return await ReduceBegunPage(partitions, memoryTicket, reducer, createNotification);
        }
        finally
        {
            foreach (var partition in partitions)
            {
                partition.Event?.Dispose();
            }
        }
    }

    /// <summary>
    /// Writes the partitions of a page through the sink's page capability.
    /// </summary>
    /// <param name="pages">The sink's <see cref="ISinkPages"/>.</param>
    /// <param name="writes">The <see cref="PageWrite"/> of each partition to write.</param>
    /// <returns>The partitions the sink reported as failed.</returns>
    /// <remarks>
    /// A sink that cannot tell how its page write went has written some, all or none of it, so every partition of the page
    /// is reported as failed with an unknown outcome and is delivered again.
    /// </remarks>
    static async Task<IEnumerable<FailedPartition>> WritePage(ISinkPages pages, IReadOnlyList<PageWrite> writes)
    {
        if (writes.Count == 0)
        {
            return [];
        }

        try
        {
            return await pages.ApplyPage([.. writes.Select(write => write.Write.AsPageWrite with { Event = write.Event })]);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [.. writes.Select(write => FailedWrite(write.Context, exception) with { OutcomeUnknown = true })];
        }
    }

    static FailedPartition FailedWrite(ReducerContext context, Exception exception) =>
        new(context.Key, context.Events.First().Context.SequenceNumber) { Reason = exception.Message };

    /// <summary>
    /// Ends the events of the partitions the client reduced, also of those whose state did not change.
    /// </summary>
    /// <param name="partitions">The <see cref="PagePartition"/> of every partition the client was given.</param>
    /// <param name="results">The <see cref="ReducerSubscriberResult"/> the client returned for each partition it answered for.</param>
    /// <returns>The partitions the sink refused while the page was reduced and written.</returns>
    /// <remarks>
    /// The client's own result stands for a partition it failed or deferred. A refusal of its event stays in the sink.
    /// </remarks>
    static FailedPartition[] EndEvents(IEnumerable<PagePartition> partitions, IReadOnlyDictionary<Key, ReducerSubscriberResult> results) =>
    [
        .. partitions
            .Where(partition => results.TryGetValue(partition.Context.Key, out var result) && result.ObserverResult.State == ObserverSubscriberState.Ok)
            .Select(partition => partition.Event?.End())
            .OfType<FailedPartition>()
    ];

    /// <summary>
    /// Reduces the partitions of a page the sink has not refused.
    /// </summary>
    /// <param name="partitions">The <see cref="PagePartition"/> of every partition in the page.</param>
    /// <param name="memoryTicket">The <see cref="ReducerMemoryTicket"/> the page entered the memory gate with.</param>
    /// <param name="reducer"><see cref="ReducerPageDelegate"/> that reduces the partitions in one call.</param>
    /// <param name="createNotification">Whether to build the notification of each change.</param>
    /// <returns>The <see cref="ReducerPageOutcome"/>, where a refused partition has a failure and no result.</returns>
    async Task<ReducerPageOutcome> ReduceBegunPage(List<PagePartition> partitions, ReducerMemoryTicket memoryTicket, ReducerPageDelegate reducer, bool createNotification)
    {
        // An earlier write of a refused partition failed and is handled again first, so there is no state to reduce from yet.
        var failures = new List<FailedPartition>();
        var admitted = new List<PagePartition>(partitions.Count);
        foreach (var partition in partitions)
        {
            if (partition.Event?.IsRefused == true && partition.Event.End() is { } refusal)
            {
                failures.Add(refusal);
            }
            else
            {
                admitted.Add(partition);
            }
        }

        if (admitted.Count == 0)
        {
            return new(_noResults, new Dictionary<Key, ReadModelChangeNotification>(), failures);
        }

        var contexts = admitted.ConvertAll(partition => partition.Context);
        var pages = Sink.IsInBulkMode ? null : Sink as ISinkPages;
        try
        {
            var stored = await ReadPage(contexts, [.. contexts.Select(context => context.Key)], pages);
            if (memoryGate is not null)
            {
                await memoryGate.ObservePage(memoryTicket, _memoryScope, contexts.Select((context, index) => (context.Key, stored[index].Stored)));
            }

            var results = await reducer([.. contexts.Select((context, index) => new ReducerPagePartition(context.Key, context.Events, stored[index].Released))]);
            var writes = await PrepareWrites(admitted, stored, results, failures);
            failures.AddRange(pages is null ? await WriteOneByOne(writes) : await WritePage(pages, writes));
            failures.AddRange(EndEvents(admitted, results));

            // A change is only announced once it is written, and a partition whose write failed has none to announce.
            var notifications = createNotification
                ? writes
                    .Where(write => !failures.Exists(failure => Equals(failure.EventSourceId.Value, write.Context.Key.Value)))
                    .ToDictionary(write => write.Context.Key, write => CreateNotification(write.Context, write.Result.ReadModelState, write.Stored.Released, write.Write.StoredState))
                : new Dictionary<Key, ReadModelChangeNotification>();

            return new(results, notifications, failures);
        }
        finally
        {
            if (pages is null)
            {
                (Sink as ISinkPagePrefetch)?.ClearPrefetchPage();
            }
        }
    }

    /// <summary>
    /// Reads the states of every partition in a page, in as few sink reads as the sink can.
    /// </summary>
    /// <param name="contexts">The <see cref="ReducerContext"/> of every partition in the page.</param>
    /// <param name="keys">The <see cref="Key"/> of every partition in the page.</param>
    /// <param name="pages">The sink's <see cref="ISinkPages"/>, or null when the page is not read and written through it.</param>
    /// <returns>The <see cref="StoredState"/> of each partition, in the order of <paramref name="contexts"/>.</returns>
    async Task<StoredState[]> ReadPage(IReadOnlyList<ReducerContext> contexts, Key[] keys, ISinkPages? pages)
    {
        var stored = new StoredState[contexts.Count];
        if (pages is not null)
        {
            var found = await pages.FindPage(keys);
            for (var index = 0; index < contexts.Count; index++)
            {
                stored[index] = await Release(found[index]);
            }

            return stored;
        }

        // Prefetching fills the open window the page joins, so its states are read in one sink read there.
        if (Sink is ISinkPagePrefetch prefetch)
        {
            await prefetch.PrefetchPage(keys);
        }

        for (var index = 0; index < contexts.Count; index++)
        {
            stored[index] = await Release(await Sink.FindOrDefault(contexts[index].Key));
        }

        return stored;
    }

    /// <summary>
    /// Works out what to write for every partition the client reduced, failing only a partition whose state cannot be prepared.
    /// </summary>
    /// <param name="partitions">The <see cref="PagePartition"/> of every partition the client was given.</param>
    /// <param name="stored">The <see cref="StoredState"/> of each partition, in the order of <paramref name="partitions"/>.</param>
    /// <param name="results">The <see cref="ReducerSubscriberResult"/> the client returned for each partition it answered for.</param>
    /// <param name="failures">The failures of the page, which the partitions that failed while being prepared are added to.</param>
    /// <returns>The writes, in page order.</returns>
    async Task<List<PageWrite>> PrepareWrites(
        List<PagePartition> partitions,
        StoredState[] stored,
        IReadOnlyDictionary<Key, ReducerSubscriberResult> results,
        List<FailedPartition> failures)
    {
        var writes = new List<PageWrite>();
        for (var index = 0; index < partitions.Count; index++)
        {
            var (context, sinkEvent) = partitions[index];

            // A partition the client failed, deferred or did not answer for writes nothing, so it is delivered again from its stored state.
            if (!results.TryGetValue(context.Key, out var result) || result.ObserverResult.State != ObserverSubscriberState.Ok)
            {
                continue;
            }

            try
            {
                if (await Prepare(context, stored[index], result) is { } write)
                {
                    writes.Add(new(context, stored[index], result, write, sinkEvent));
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add(FailedWrite(context, exception));
            }
        }

        return writes;
    }

    /// <summary>
    /// Writes the partitions of a page one at a time, failing only a partition whose write throws.
    /// </summary>
    /// <param name="writes">The <see cref="PageWrite"/> of each partition to write.</param>
    /// <returns>The partitions the sink reported as failed.</returns>
    async Task<IEnumerable<FailedPartition>> WriteOneByOne(IEnumerable<PageWrite> writes)
    {
        var failures = new List<FailedPartition>();
        foreach (var write in writes)
        {
            try
            {
                failures.AddRange(await Apply(write.Write, write.Event));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add(FailedWrite(write.Context, exception));
            }
        }

        return failures;
    }

    /// <summary>
    /// Represents a partition of a page.
    /// </summary>
    /// <param name="Context">The <see cref="ReducerContext"/> of the partition.</param>
    /// <param name="Event">The <see cref="SinkEvent"/> of its delivery, if any.</param>
    sealed record PagePartition(ReducerContext Context, SinkEvent? Event);

    /// <summary>
    /// Represents a partition of a page that has a state to write.
    /// </summary>
    /// <param name="Context">The <see cref="ReducerContext"/> of the partition.</param>
    /// <param name="Stored">The <see cref="StoredState"/> it was reduced from.</param>
    /// <param name="Result">The <see cref="ReducerSubscriberResult"/> the client returned.</param>
    /// <param name="Write">The <see cref="PreparedWrite"/> to apply.</param>
    /// <param name="Event">The <see cref="SinkEvent"/> of its delivery, if any.</param>
    sealed record PageWrite(ReducerContext Context, StoredState Stored, ReducerSubscriberResult Result, PreparedWrite Write, SinkEvent? Event);
}
