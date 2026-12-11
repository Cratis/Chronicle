// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Releases the namespace's caches on all active silos.</summary>
/// <param name="grainFactory">The grain factory for inventory and silo-addressed cache release.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The clock for the bounded wait.</param>
public sealed class NamespaceCacheRelease(
    IGrainFactory grainFactory,
    ILogger<NamespaceCacheRelease> logger,
    TimeProvider? timeProvider = null) : INamespaceCacheRelease
{
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;

    /// <inheritdoc/>
    public async Task<bool> TryForgetEverywhere(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget)
    {
        using var timeout = new CancellationTokenSource(budget, _clock);
        Dictionary<SiloAddress, SiloStatus> hosts;
        try
        {
            hosts = await grainFactory.GetGrain<IManagementGrain>(0).GetHosts(onlyActive: true).WaitAsync(timeout.Token);
        }
        catch (Exception exception) when (CanTolerate(exception))
        {
            logger.NamespaceCacheInventoryFailed(eventStore, @namespace, exception);
            return false;
        }

        var acknowledgements = await Task.WhenAll(hosts.Keys.Select(silo => TryForget(silo, eventStore, @namespace, timeout.Token)));
        return acknowledgements.All(acknowledged => acknowledged);
    }

    static bool CanTolerate(Exception exception) =>
        exception is not (OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException);

    async Task<bool> TryForget(SiloAddress silo, EventStoreName eventStore, EventStoreNamespaceName @namespace, CancellationToken timeout)
    {
        try
        {
            if (await grainFactory.GetSiloNamespaceCaches(silo).Forget(eventStore, @namespace).WaitAsync(timeout)) return true;
            logger.NamespaceCacheTargetUnavailable(silo, eventStore, @namespace);
        }
        catch (Exception exception) when (CanTolerate(exception))
        {
            logger.NamespaceCacheReleaseFailed(silo, eventStore, @namespace, exception);
        }
        return false;
    }
}
