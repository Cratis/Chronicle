// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Looks for event stores that still owe a constraint index rebuild, and has their <see cref="IConstraintReindexReconciler"/> start it.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the obligations.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
/// <param name="logger">The logger.</param>
/// <param name="clusterReleases">The releases the cluster runs.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>.</param>
/// <remarks>
/// Every silo looks. The reconciler has one activation per event store, so the silos do not compete. An event store that owes
/// nothing costs one read, and none of its grains are activated.
/// </remarks>
public sealed class ConstraintReindexReconciliation(
    IStorage storage,
    IGrainFactory grainFactory,
    ILogger<ConstraintReindexReconciliation> logger,
    IClusterReleases? clusterReleases = null,
    TimeProvider? timeProvider = null) : ILifecycleParticipant<ISiloLifecycle>, IDisposable
{
    /// <summary>
    /// Leaves the silo time to publish its release and to finish starting.
    /// </summary>
    static readonly TimeSpan _firstSweepDelay = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _sweepInterval = TimeSpan.FromMinutes(5);

    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    CancellationTokenSource? _cancellation;
    Task _loop = Task.CompletedTask;

    /// <inheritdoc/>
    public void Dispose() => _cancellation?.Dispose();

    /// <inheritdoc/>
    public void Participate(ISiloLifecycle lifecycle) =>
        lifecycle.Subscribe(nameof(ConstraintReindexReconciliation), ServiceLifecycleStage.Active, Start, Stop);

    /// <summary>
    /// Looks at every event store once.
    /// </summary>
    /// <param name="cancellationToken">Ends the sweep. Any other cancellation is a failure like any other.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Sweep(CancellationToken cancellationToken = default)
    {
        if (!ConstraintReindexObligationsFloor.IsReached(clusterReleases))
        {
            return;
        }

        foreach (var eventStore in await storage.GetEventStores())
        {
            try
            {
                var obligations = await storage.GetEventStore(eventStore).ConstraintReindexObligations.GetAll();
                if (obligations.Count > 0)
                {
                    await grainFactory.GetGrain<IConstraintReindexReconciler>(eventStore).Reconcile();
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.SweepFailedForEventStore(eventStore, ex);
            }
        }
    }

    Task Start(CancellationToken cancellationToken)
    {
        _cancellation = new();
        _loop = DetachedExecution.Run(() => Loop(_cancellation.Token));
        return Task.CompletedTask;
    }

    async Task Stop(CancellationToken cancellationToken)
    {
        if (_cancellation is null) return;
        await _cancellation.CancelAsync();
        try
        {
            await _loop.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Stopping: what is owed stays stored and is found on the next start.
        }
    }

    async Task Loop(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_firstSweepDelay, _time, cancellationToken);
            using var timer = new PeriodicTimer(_sweepInterval, _time);
            do
            {
                try
                {
                    await Sweep(cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    logger.SweepFailed(ex);
                }
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopping.
        }
    }
}
