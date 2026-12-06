// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Services.Observation.Reactors.for_Reactors.when_registering;

public class and_the_client_disconnects_during_verification : given.a_registration
{
    protected override IRegistrationTelemetry Telemetry { get; } = Substitute.For<IRegistrationTelemetry>();

    protected override IConnectionOwnership CreateConnectionOwnership() => new ConnectionOwnership();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_record_one_cancelled_outcome_and_duration(bool denyAsTheStreamIsDisposed)
    {
        var verification = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reservation = Substitute.For<IConnectionReservation>();
        _grainFactory.GetGrain<IConnectionReservation>("connection", Arg.Any<string>()).Returns(reservation);
        reservation.IsHeldBy(AuthenticatedCalls.OwnerOf("caller")).Returns(_ =>
        {
            if (denyAsTheStreamIsDisposed)
            {
                // Close the stream before returning the denial so both paths finish in this call.
                Disconnect();
                verification.SetResult(false);
            }

            return verification.Task;
        });

        try
        {
            Connect(callContext: AuthenticatedCalls.As("caller"));
            if (!denyAsTheStreamIsDisposed)
            {
                Disconnect();
            }

            _ = reservation.Received(1).IsHeldBy(AuthenticatedCalls.OwnerOf("caller"));
            Telemetry.Received(1).Received(RegistrationKind.Reactors, 1);
            Telemetry.Received(1).Outcome(RegistrationKind.Reactors, Arg.Any<KernelRegistrationOutcome>());
            Telemetry.Received(1).Outcome(RegistrationKind.Reactors, KernelRegistrationOutcome.Cancelled);
            Telemetry.Received(1).Duration(RegistrationKind.Reactors, Arg.Any<TimeSpan>());
        }
        finally
        {
            verification.TrySetResult(false);
        }
    }
}
