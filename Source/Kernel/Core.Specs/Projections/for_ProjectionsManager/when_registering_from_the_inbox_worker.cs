// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

public class when_registering_from_the_inbox_worker : given.a_projections_manager_grain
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
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Deferred, RegistrationKind.Projections);
        await _grain.Register([CreateDefinition("projection", "read-model")]);
    }

    [Fact] void should_not_count_a_client_answer() => _telemetry.DidNotReceiveWithAnyArgs().Outcome(default, default);
    [Fact] void should_measure_the_entered_engine_phase_once() => _telemetry.Received(1).Phase(RegistrationKind.Projections, RegistrationTelemetry.PhaseName.Engine, Arg.Any<TimeSpan>());
}
