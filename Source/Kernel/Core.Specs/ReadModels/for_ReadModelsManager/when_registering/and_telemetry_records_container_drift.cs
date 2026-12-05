// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_telemetry_records_container_drift : given.a_read_models_manager
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();

    protected override ISinkConfigurations SinkConfigurations
    {
        get
        {
            _silo.AddService(_telemetry);
            return base.SinkConfigurations;
        }
    }

    async Task Because()
    {
        var first = DefinitionFor("model", "Display name");
        await _manager.Register([first]);
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.ReadModels);
        await Catch.Exception(() => _manager.Register([first with { ContainerName = "another-container" }]));
    }

    [Fact] void should_count_the_client_refusal() => _telemetry.Received(1).Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Refused);
    [Fact] void should_not_count_an_applying_phase() => _telemetry.DidNotReceive().Phase(RegistrationKind.ReadModels, RegistrationTelemetry.PhaseName.Applying, Arg.Any<TimeSpan>());
}
