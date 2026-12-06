// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations.for_RegistrationTelemetry;

public class when_the_meter_is_absent : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() =>
    {
        var telemetry = new RegistrationTelemetry((Meter?)null);
        telemetry.Received(RegistrationKind.Projections, 0);
        telemetry.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Unchanged);
        telemetry.DeferredCompletion(RegistrationKind.Projections, true);
        telemetry.Duration(RegistrationKind.Projections, TimeSpan.Zero);
        telemetry.Phase(RegistrationKind.Projections, RegistrationTelemetry.PhaseName.Detecting, TimeSpan.Zero);
    });

    [Fact] void should_not_fail() => _error.ShouldBeNull();
}
