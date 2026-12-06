// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Tells, for one sweep, whether the clients a durable subscription names are connected anywhere in the cluster.
/// </summary>
/// <remarks>
/// A durable record is not proof that a client is alive. Each distinct connection is looked up once per instance,
/// so an instance is meant to live for one pass and is not registered in the container. It is used sequentially.
/// </remarks>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> to look the connections up with.</param>
public class NamedClientPresence(IGrainFactory grainFactory)
{
    readonly Dictionary<(string Silo, string ConnectionId), Task<bool>> _lookups = [];

    /// <summary>
    /// Checks the targets and standbys of a record.
    /// </summary>
    /// <param name="record">The <see cref="ObserverDurableSubscription"/> to check.</param>
    /// <returns>The <see cref="NamedClientsState"/>; connected as soon as one named client is, unknown when none is and a lookup failed.</returns>
    public async Task<NamedClientsState> Of(ObserverDurableSubscription record)
    {
        var named = record.Targets
            .Select(target => (target.Silo, target.ConnectionId))
            .Concat((record.Standbys ?? []).Select(standby => (standby.Silo, standby.ConnectionId)));

        var unknown = false;
        foreach (var client in named)
        {
            try
            {
                if (await IsConnected(client.Silo, client.ConnectionId))
                {
                    return NamedClientsState.Connected;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                unknown = true;
            }
        }

        return unknown ? NamedClientsState.Unknown : NamedClientsState.Absent;
    }

    Task<bool> IsConnected(string silo, string connectionId)
    {
        var key = (silo, connectionId);
        if (!_lookups.TryGetValue(key, out var lookup))
        {
            lookup = Lookup(silo, connectionId);
            _lookups[key] = lookup;
        }

        return lookup;
    }

    async Task<bool> Lookup(string silo, string connectionId) =>
        await ConnectedClientsLocator.Find(grainFactory, SiloAddress.FromParsableString(silo), new ConnectionId(connectionId)) is not null;
}
