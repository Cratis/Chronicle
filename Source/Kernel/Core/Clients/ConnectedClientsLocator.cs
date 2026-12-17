// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Helpers;
using Orleans.Runtime.Messaging;

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Finds the connection registry holding a client, wherever in the cluster it is.
/// </summary>
/// <remarks>
/// A client registers on the silo that receives its <c language="csharp">Connect</c> call, but its keep-alives and the streams of its
/// reactors and reducers reach whichever silo the load balancer picks. Looking only at the registry of the silo
/// a call landed on reported a connected client as <see cref="ClientIsNotConnected"/> and let its registration expire (#5665).
/// Observers and reactors of one client all ask about the same connection, so lookups for the same connection that
/// are running at the same moment share one answer. Nothing is cached: a lookup that arrives after the running one
/// completed asks again, so an answer is never older than one lookup.
/// </remarks>
public static class ConnectedClientsLocator
{
    static readonly TimeSpan _retryInterval = TimeSpan.FromMilliseconds(250);
    static readonly TimeSpan _minimumTimerDelay = TimeSpan.FromMilliseconds(1);
    static readonly SingleFlight<(IGrainFactory GrainFactory, SiloAddress Preferred, ConnectionId ConnectionId), IConnectedClients?> _lookups = new();

    /// <summary>
    /// Finds the registry holding a connection, preferring the given silo.
    /// </summary>
    /// <param name="grainFactory">The grain factory.</param>
    /// <param name="preferred">The silo to look at first, normally the one handling the call.</param>
    /// <param name="connectionId">The connection to find.</param>
    /// <returns>The registry holding the connection, or null when no silo does.</returns>
    public static Task<IConnectedClients?> Find(IGrainFactory grainFactory, SiloAddress preferred, ConnectionId connectionId)
    {
        if (connectionId is null || connectionId == ConnectionId.NotSet) return Task.FromResult<IConnectedClients?>(null);

        return _lookups.Run((grainFactory, preferred, connectionId), () => Lookup(grainFactory, preferred, connectionId));
    }

    /// <summary>
    /// Finds the registry holding a connection like <see cref="Find"/>, and keeps looking for a bounded window while it finds none.
    /// </summary>
    /// <remarks>
    /// A silo that took over after another one left has a registry that starts out empty; a client on it is registered again
    /// by its next keep-alive response. A lookup that lands in between would otherwise end the client's session.
    /// A transient silo failure counts as a miss. Expiration and cancellation end only this caller's wait, not a shared lookup.
    /// </remarks>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> for reaching the registries.</param>
    /// <param name="preferred">The <see cref="SiloAddress"/> of the silo asked first.</param>
    /// <param name="connectionId">The <see cref="ConnectionId"/> to find.</param>
    /// <param name="window">How long to keep looking.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> measuring the window and pacing the lookups.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The <see cref="IConnectedClients"/> holding the connection, or null when none did within the window.</returns>
    public static async Task<IConnectedClients?> FindWithin(
        IGrainFactory grainFactory,
        SiloAddress preferred,
        ConnectionId connectionId,
        TimeSpan window,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default)
    {
        var started = timeProvider.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = window - timeProvider.GetElapsedTime(started);
            if (remaining < _minimumTimerDelay) return null;

            var lookup = Find(grainFactory, preferred, connectionId);
            remaining = window - timeProvider.GetElapsedTime(started);
            var found = await WaitForLookup(lookup, remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, timeProvider, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            remaining = window - timeProvider.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero) return null;
            if (found is not null) return found;

            // A sub-millisecond delay completes synchronously instead of pacing another miss.
            if (remaining < _minimumTimerDelay) return null;

            await Task.Delay(remaining < _retryInterval ? remaining : _retryInterval, timeProvider, cancellationToken);
        }
    }

    /// <summary>
    /// Gets the window a lookup keeps looking for: the span a keep-alive response may take to register a client again, which is
    /// the same span after which the kernel stops treating a missing registration as restorable.
    /// </summary>
    /// <param name="staleThresholdSeconds">Seconds a client can go unseen before it is considered disconnected.</param>
    /// <param name="keepAliveIntervalSeconds">Seconds between keep-alives.</param>
    /// <returns>The window.</returns>
    internal static TimeSpan SettleWindow(int staleThresholdSeconds, int keepAliveIntervalSeconds) =>
        TimeSpan.FromSeconds(Math.Max(staleThresholdSeconds - keepAliveIntervalSeconds, keepAliveIntervalSeconds));

    static async Task<IConnectedClients?> WaitForLookup(Task<IConnectedClients?> lookup, TimeSpan remaining, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        try
        {
            return await lookup.WaitAsync(remaining, timeProvider, cancellationToken);
        }
        catch (Exception exception) when (exception is OrleansMessageRejectionException or SiloUnavailableException or ConnectionFailedException or TimeoutException)
        {
            return null;
        }
    }

    static async Task<IConnectedClients?> Lookup(IGrainFactory grainFactory, SiloAddress preferred, ConnectionId connectionId)
    {
        var local = grainFactory.GetConnectedClients(preferred);
        if (await local.IsConnected(connectionId)) return local;

        var hosts = await grainFactory.GetGrain<IManagementGrain>(0).GetHosts(onlyActive: true);
        foreach (var silo in hosts.Keys.Where(silo => !silo.Equals(preferred)))
        {
            var clients = grainFactory.GetConnectedClients(silo);
            if (await clients.IsConnected(connectionId)) return clients;
        }

        return null;
    }
}
