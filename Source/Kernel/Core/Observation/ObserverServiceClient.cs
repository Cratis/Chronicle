// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Runtime.Services;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserverServiceClient"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ObserverServiceClient"/> class.
/// </remarks>
/// <param name="grainFactory"><see cref="IGrainFactory"/> to use for getting grains.</param>
/// <param name="serviceProvider"><see cref="IServiceProvider"/> for getting services.</param>
public class ObserverServiceClient(IGrainFactory grainFactory, IServiceProvider serviceProvider) : GrainServiceClient<IObserverService>(serviceProvider), IObserverServiceClient
{
    readonly IManagementGrain _managementGrain = grainFactory.GetGrain<IManagementGrain>(1);

    /// <inheritdoc/>
    public async Task BeginReplayFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.BeginReplayFor(observerDetails));

    /// <inheritdoc/>
    public async Task ResumeReplayFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.ResumeReplayFor(observerDetails));

    /// <inheritdoc/>
    public async Task EndReplayFor(ObserverDetails observerDetails) => _ = await TryFinalizeReplayFor(observerDetails);

    /// <inheritdoc/>
    public async Task<bool> TryFinalizeReplayFor(ObserverDetails observerDetails)
    {
        if (!ObserverService.RebuildsReadModel(observerDetails))
        {
            await ForEachGrainService(service => service.EndReplayFor(observerDetails));
            return false;
        }

        var hosts = await _managementGrain.GetHosts(true);
        return await FinalizeProjectionReplay([.. hosts.Keys.Select(GetGrainService)], observerDetails);
    }

    /// <inheritdoc/>
    public async Task AbandonReplayFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.AbandonReplayFor(observerDetails));

    /// <inheritdoc/>
    public async Task<bool> FlushReplayFor(ObserverDetails observerDetails)
    {
        var hosts = await _managementGrain.GetHosts(true);
        var flushed = await Task.WhenAll(hosts.Keys.Select(host => GetGrainService(host).FlushReplayFor(observerDetails)));
        return flushed.All(cleanly => cleanly);
    }

    /// <inheritdoc/>
    public async Task BeginReplayPartitionFor(ObserverDetails observerDetails, Key partition) => await ForEachGrainService(service => service.BeginReplayPartitionFor(observerDetails, partition));

    /// <inheritdoc/>
    public async Task EndReplayPartitionFor(ObserverDetails observerDetails, Key partition) => await ForEachGrainService(service => service.EndReplayPartitionFor(observerDetails, partition));

    /// <inheritdoc/>
    public async Task BeginCatchupFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.BeginCatchupFor(observerDetails));

    /// <inheritdoc/>
    public async Task ResumeCatchupFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.ResumeCatchupFor(observerDetails));

    /// <inheritdoc/>
    public async Task EndCatchupFor(ObserverDetails observerDetails) => await ForEachGrainService(service => service.EndCatchupFor(observerDetails));

    /// <inheritdoc/>
    public async Task SettleWritesFor(ObserverDetails observerDetails, Key key)
    {
        var hosts = await _managementGrain.GetHosts(false);
        await SettleSilosFor(hosts, GetGrainService, observerDetails, key);
    }

    /// <inheritdoc/>
    public async Task<Guid[]> FlushFor(ObserverDetails observerDetails, bool replay) =>
        (await FlushAllFor(observerDetails, replay)).Values.SelectMany(windows => windows).ToArray();

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<SiloAddress, Guid[]>> FlushAllFor(ObserverDetails observerDetails, bool replay)
    {
        var hosts = await _managementGrain.GetHosts(true);
        return await FlushSilosFor(hosts.Keys.ToDictionary(host => host, GetGrainService), observerDetails, replay);
    }

    /// <summary>
    /// Settle the writes held back for a partition on every silo that can hold any.
    /// </summary>
    /// <param name="hosts">Every silo membership knows, with its status.</param>
    /// <param name="getSilo">Gets the <see cref="IObserverService"/> of a silo.</param>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <param name="key">The partition to settle.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A silo that is leaving can still hold back a write and may not answer, so it can not be skipped. The caller keeps
    /// the partition held until the silo is gone. A silo that joins later has no write held back for the partition.
    /// </remarks>
    /// <exception cref="ObserverFlushFailed">A silo is leaving, or no silo is active.</exception>
    internal static async Task SettleSilosFor(IReadOnlyDictionary<SiloAddress, SiloStatus> hosts, Func<SiloAddress, IObserverService> getSilo, ObserverDetails observerDetails, Key key)
    {
        var active = hosts.Where(host => host.Value == SiloStatus.Active).Select(host => host.Key).ToArray();
        if (active.Length == 0 || hosts.Values.Any(status => status is SiloStatus.ShuttingDown or SiloStatus.Stopping))
        {
            throw new ObserverFlushFailed();
        }

        await Task.WhenAll(active.Select(host => getSilo(host).SettleWritesFor(observerDetails, key)));
    }

    /// <summary>
    /// Flush every silo and preserve its identity alongside the window identities it reports.
    /// </summary>
    /// <param name="silos">The grain service for each active silo.</param>
    /// <param name="observerDetails">The observer to flush.</param>
    /// <param name="replay">Whether the observer is replaying.</param>
    /// <returns>The windows confirmed by each silo.</returns>
    /// <exception cref="ObserverFlushFailed">No active silo could confirm the writes.</exception>
    internal static async Task<IReadOnlyDictionary<SiloAddress, Guid[]>> FlushSilosFor(
        IReadOnlyDictionary<SiloAddress, IObserverService> silos,
        ObserverDetails observerDetails,
        bool replay)
    {
        if (silos.Count == 0)
        {
            throw new ObserverFlushFailed();
        }

        var pending = silos.Select(async silo =>
            KeyValuePair.Create(silo.Key, await silo.Value.FlushFor(observerDetails, replay))).ToArray();
        try
        {
            var results = await Task.WhenAll(pending);
            return results.ToDictionary(result => result.Key, result => result.Value);
        }
        catch (BulkWindowHasFailedWrites error) when (error.GetType() == typeof(BulkWindowHasFailedWrites))
        {
            // A marked window only stands on its own if no other silo failed to answer or cancelled.
            var otherFailure = pending.SelectMany(task => task.Exception?.InnerExceptions.AsEnumerable() ?? [])
                .FirstOrDefault(failure => failure.GetType() != typeof(BulkWindowHasFailedWrites));
            if (otherFailure is not null) ExceptionDispatchInfo.Throw(otherFailure);

            var cancelled = Array.Find(pending, task => task.IsCanceled);
            if (cancelled is not null) await cancelled;
            throw;
        }
    }

    /// <summary>
    /// Finalizes a projection replay across the silos of the cluster.
    /// </summary>
    /// <remarks>
    /// Every silo holds its own sink, and only the silo the replay ran on holds back its last writes. Ending the replay
    /// promotes the rebuilt read model, and the first silo to end it does the promoting - so if a silo with nothing held
    /// back ended it first, the replaying silo's final writes would land in a replay container nothing reads, and the
    /// promoted read model would be missing them. Every silo therefore flushes before any silo ends the replay.
    /// </remarks>
    /// <param name="silos">The <see cref="IObserverService"/> of every silo in the cluster.</param>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>True once the replay has been finalized.</returns>
    /// <exception cref="ReplayFinalizationFailed">No silo finalized the replay.</exception>
    /// <exception cref="ReplayAbandoned">A silo flushed with failed partitions, so the replay was abandoned instead of promoted.</exception>
    internal static async Task<bool> FinalizeProjectionReplay(IReadOnlyCollection<IObserverService> silos, ObserverDetails observerDetails)
    {
        bool[] flushedCleanly = [];
        Exception? flushError = null;
        try
        {
            flushedCleanly = await Task.WhenAll(silos.Select(silo => silo.FlushReplayFor(observerDetails)));
        }
        catch (Exception exception)
        {
            flushError = exception;
        }

        // A final flush that left failed partitions - or that could not complete at all - means what the replay rebuilt
        // may be incomplete. Nothing is promoted: every silo leaves replay mode and the read model keeps the state it had
        // before the replay started.
        if (flushError is not null || Array.Exists(flushedCleanly, cleanly => !cleanly))
        {
            await AbandonProjectionReplay(silos, observerDetails, flushError);
            throw flushError is null ? new ReplayAbandoned() : new ReplayAbandoned(flushError);
        }

        var results = await Task.WhenAll(silos.Select(silo => silo.TryFinalizeReplayFor(observerDetails)));
        EnsureProjectionReplayFinalized(results);
        return true;
    }

    /// <summary>
    /// Ensure at least one silo finalized a projection replay.
    /// </summary>
    /// <param name="results">Whether each silo finalized the replay.</param>
    /// <exception cref="ReplayFinalizationFailed">No silo finalized the replay.</exception>
    internal static void EnsureProjectionReplayFinalized(IEnumerable<bool> results)
    {
        if (!results.Any(_ => _))
        {
            throw new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext);
        }
    }

    static async Task AbandonProjectionReplay(IReadOnlyCollection<IObserverService> silos, ObserverDetails observerDetails, Exception? flushError)
    {
        try
        {
            await Task.WhenAll(silos.Select(silo => silo.AbandonReplayFor(observerDetails)));
        }
        catch (Exception exception)
        {
            // Keep the reason the flush failed as well as the reason abandoning it failed.
            throw new ReplayAbandoned(flushError is null ? exception : new AggregateException(flushError, exception));
        }
    }

    async Task ForEachGrainService(Func<IObserverService, Task> callback)
    {
        var hosts = await _managementGrain.GetHosts(true);
        var tasks = hosts.Keys.Select(host => callback(GetGrainService(host)));
        await Task.WhenAll(tasks);
    }
}