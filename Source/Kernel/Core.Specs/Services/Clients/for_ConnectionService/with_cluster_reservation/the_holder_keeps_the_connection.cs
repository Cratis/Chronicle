// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_cluster_reservation;

public class the_holder_keeps_the_connection : given.a_two_silo_cluster
{
    readonly TaskCompletionSource<TimeSpan> _renewed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _result;
    TimeSpan _lease;
    TimeSpan _renewedAt;

    protected override IConnectionReservation Decorate(IConnectionReservation grain) => new Watching(grain, _clock, _renewed);

    void Establish() => _serviceA.RegistrationTimeProvider = _clock;

    async Task Because()
    {
        _result = await Open(_serviceA, AuthenticatedCalls.As("alice"));
        _lease = await ClaimedLease();

        // Let a heartbeat check the reservation just before renewal is due, then let the next one reach the deadline.
        _clock.Advance(TimeSpan.FromSeconds(2) - TimeSpan.FromTicks(1));
        await KeepAlivesReached(2);
        _clock.Advance(TimeSpan.FromTicks(1));
        _renewedAt = await _renewed.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_be_served() => _result.ShouldBeNull();
    [Fact] void should_claim_a_thirty_second_lease_with_the_default_keep_alive() => _lease.ShouldEqual(TimeSpan.FromSeconds(30));
    [Fact] void should_renew_the_same_stream_after_two_keep_alive_intervals() => _renewedAt.ShouldEqual(TimeSpan.FromSeconds(2));

    sealed class Watching(IConnectionReservation inner, ManualClock clock, TaskCompletionSource<TimeSpan> renewed) : IConnectionReservation
    {
        readonly HashSet<Guid> _seen = [];

        public Task<bool> Claim(ConnectionOwner owner, SiloAddress silo, Guid token, TimeSpan lease)
        {
            if (!_seen.Add(token)) renewed.TrySetResult(clock.GetElapsedTime(0));
            return inner.Claim(owner, silo, token, lease);
        }

        public Task<bool> IsHeldBy(ConnectionOwner owner) => inner.IsHeldBy(owner);

        public Task Release(ConnectionOwner owner, Guid token) => inner.Release(owner, token);
    }
}
