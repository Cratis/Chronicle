// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

public class when_registering_with_a_client_marker : given.a_projections_manager_grain
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();

    protected override ISubscriptionAdmission CreateThrottle()
    {
        _silo.AddService(_telemetry);
        return base.CreateThrottle();
    }

    async Task Because()
    {
        _readModelDefinitions = [CreateReadModelDefinition("read-model")];
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections);
        await _grain.Register([CreateDefinition("projection", "read-model")]);
        await _grain.Register([CreateDefinition("projection", "read-model")]);
    }

    [Fact] void should_count_one_application() => _telemetry.Received(1).Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Applied);
    [Fact] void should_count_one_ignored_repeat() => _telemetry.Received(1).Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Ignored);
    [Fact] void should_measure_the_entered_engine_phase_once() => _telemetry.Received(1).Phase(RegistrationKind.Projections, RegistrationTelemetry.PhaseName.Engine, Arg.Any<TimeSpan>());
}
