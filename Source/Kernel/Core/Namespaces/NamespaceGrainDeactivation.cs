// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;
using Orleans.Core.Internal;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Deactivates grains belonging to a namespace across the cluster.
/// </summary>
/// <param name="grainFactory">The grain factory for fetching the inventory and requesting deactivation.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The clock for the bounded wait.</param>
public class NamespaceGrainDeactivation(
    IGrainFactory grainFactory,
    ILogger<NamespaceGrainDeactivation> logger,
    TimeProvider? timeProvider = null) : INamespaceGrainDeactivation
{
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// Gets the interval between inventory checks while waiting for deactivation.
    /// </summary>
    internal TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Gets the maximum time to wait for deactivation after requesting it.
    /// </summary>
    internal TimeSpan WaitTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <inheritdoc/>
    public async Task DeactivateGrainsOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, bool waitUntilDeactivated)
    {
        var management = grainFactory.GetGrain<IManagementGrain>(0);
        var ids = await GetMatchingGrains(management, eventStore, @namespace);
        logger.DeactivatingGrains(ids.Length, eventStore, @namespace);
        await Task.WhenAll(ids.Select(Deactivate));

        if (waitUntilDeactivated && ids.Length > 0)
        {
            await WaitForDeactivation(management, eventStore, @namespace, ids.Length);
        }
    }

    /// <inheritdoc/>
    public async Task<Task> RequestDeactivationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget)
    {
        var ids = await GetMatchingGrainsWithin(budget, eventStore, @namespace);
        logger.DeactivatingGrains(ids.Length, eventStore, @namespace);
        return Task.WhenAll(ids.Select(Deactivate));
    }

    /// <inheritdoc/>
    public async Task<bool> TryDrain(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget)
    {
        var ids = await GetMatchingGrainsWithin(budget, eventStore, @namespace);
        if (ids.Length == 0) return true;
        logger.DeactivatingGrains(ids.Length, eventStore, @namespace);

        // Each request logs its own failure, so the requests are left to complete on their own.
        _ = Task.WhenAll(ids.Select(Deactivate));
        return false;
    }

    static async Task<GrainId[]> GetMatchingGrains(IManagementGrain management, EventStoreName eventStore, EventStoreNamespaceName @namespace, CancellationToken cancellationToken = default)
    {
        var activations = await management.GetDetailedGrainStatistics().WaitAsync(cancellationToken);
        return [.. activations.Select(activation => activation.GrainId).Where(id => !IsLifecycleOwner(id) && NamespaceGrainKeys.BelongsTo(id, eventStore, @namespace)).Distinct()];
    }

    /// <summary>
    /// Determines whether a grain is the namespace lifecycle owner, which drives removal itself and so must not wait on its own deactivation.
    /// </summary>
    /// <param name="id">The grain identifier.</param>
    /// <returns>Whether the grain is the lifecycle owner.</returns>
    static bool IsLifecycleOwner(GrainId id) => id.Type.ToString() == NamespaceIncarnation.GrainTypeName;

    async Task<GrainId[]> GetMatchingGrainsWithin(TimeSpan budget, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        using var timeout = new CancellationTokenSource(budget, _timeProvider);
        try
        {
            return await GetMatchingGrains(grainFactory.GetGrain<IManagementGrain>(0), eventStore, @namespace, timeout.Token);
        }
        catch (OperationCanceledException exception) when (exception.CancellationToken == timeout.Token)
        {
            // Only this budget becomes a timeout; any other cancellation belongs to the caller and propagates.
            throw new NamespaceGrainInventoryTimedOut(eventStore, @namespace, budget);
        }
    }

    async Task Deactivate(GrainId id)
    {
        try
        {
            await grainFactory.GetGrain<IGrainManagementExtension>(id).DeactivateOnIdle();
        }
        catch (Exception exception)
        {
            logger.GrainDeactivationFailed(id, exception);
        }
    }

    async Task WaitForDeactivation(IManagementGrain management, EventStoreName eventStore, EventStoreNamespaceName @namespace, int remaining)
    {
        using var timeout = new CancellationTokenSource(WaitTimeout, _timeProvider);
        try
        {
            while (remaining > 0)
            {
                await Task.Delay(PollInterval, _timeProvider, timeout.Token);
                remaining = (await GetMatchingGrains(management, eventStore, @namespace, timeout.Token)).Length;
            }
        }
        catch (OperationCanceledException exception) when (exception.CancellationToken == timeout.Token)
        {
            logger.GrainDeactivationTimedOut(remaining, eventStore, @namespace);
        }
    }
}
