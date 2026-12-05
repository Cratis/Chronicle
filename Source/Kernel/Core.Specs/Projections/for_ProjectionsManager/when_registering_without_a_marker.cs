// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

public class when_registering_without_a_marker : given.a_projections_manager_grain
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
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.None, RegistrationKind.Projections);
        await _grain.Register([CreateDefinition("projection", "read-model")]);
    }

    [Fact] void should_not_count_application_or_phases() => _telemetry.ReceivedCalls().ShouldBeEmpty();
}
