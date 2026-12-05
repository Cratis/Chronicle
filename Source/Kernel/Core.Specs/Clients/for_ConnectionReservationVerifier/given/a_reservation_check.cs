// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Services.Clients.for_ConnectionService.given;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier.given;

public class a_reservation_check : Specification
{
    protected const string Id = "connection";
    protected static readonly ConnectionOwner Alice = new("issuer", "alice");
    protected static readonly TimeSpan SharedTimeout = TimeSpan.FromSeconds(1);
    protected readonly RegistrationClock _sharedClock = new();
    protected readonly TaskCompletionSource<bool> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConnectionOwnership _ownership = new();
    IConnectionReservationVerifier _verifier;
    protected IGrainFactory _factory;
    protected IConnectionReservation _reservation;

    void Establish()
    {
        _factory = Substitute.For<IGrainFactory>();
        _reservation = Substitute.For<IConnectionReservation>();
        _factory.GetGrain<IConnectionReservation>(Id).Returns(_reservation);
        _reservation.IsHeldBy(Alice).Returns(_pending.Task);
        _verifier = new ConnectionReservationVerifier(
            _factory,
            Options.Create(new ChronicleOptions { Clustering = new() { ResponseTimeout = SharedTimeout } }),
            _sharedClock);
    }

    protected ValueTask<ConnectionAccessOutcome> Verify(
        string connectionId,
        ConnectionOwner owner,
        CancellationToken cancellationToken = default) =>
        _ownership.Verify(_factory, _verifier, connectionId, owner, TimeSpan.FromSeconds(5), TimeProvider.System, cancellationToken);

    protected ValueTask<ConnectionAccessOutcome> VerifyOnClock(
        string connectionId,
        ConnectionOwner owner,
        TimeSpan timeout,
        TimeProvider waiterClock) =>
        _ownership.Verify(_factory, _verifier, connectionId, owner, timeout, waiterClock, CancellationToken.None);
}
