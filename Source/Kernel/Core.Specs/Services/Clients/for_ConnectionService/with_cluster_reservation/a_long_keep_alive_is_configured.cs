// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_cluster_reservation;

public class a_long_keep_alive_is_configured : given.a_two_silo_cluster
{
    TimeSpan _lease;

    /// <inheritdoc/>
    protected override Configuration.Clients ConnectedClientsOptions => new() { KeepAliveIntervalSeconds = 20 };

    async Task Because()
    {
        await Open(_serviceA, AuthenticatedCalls.As("alice"));
        _lease = await ClaimedLease();
    }

    [Fact] void should_claim_a_lease_of_four_keep_alive_intervals() => _lease.ShouldEqual(TimeSpan.FromSeconds(80));
}
