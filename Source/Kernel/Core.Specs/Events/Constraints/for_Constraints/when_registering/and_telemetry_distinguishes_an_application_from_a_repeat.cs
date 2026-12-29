// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orleans.BroadcastChannel;
using Orleans.TestKit;

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

public class and_telemetry_distinguishes_an_application_from_a_repeat : Specification
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    Constraints _grain;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        var services = Substitute.For<IKeyedServiceProvider>();
        var client = Substitute.For<IClusterClient>();
        var broadcasts = Substitute.For<IBroadcastChannelProvider>();
        client.ServiceProvider.Returns(services);
        services.GetRequiredKeyedService(typeof(IBroadcastChannelProvider), WellKnownBroadcastChannelNames.ConstraintsChanged).Returns(broadcasts);
        broadcasts.GetChannelWriter<ConstraintsChanged>(Arg.Any<ChannelId>()).Returns(Substitute.For<IBroadcastChannelWriter<ConstraintsChanged>>());
        silo.AddService(client);
        silo.AddService(Substitute.For<IConstraintIndexes>());
        silo.AddService(Substitute.For<Storage.IStorage>());
        silo.AddService(Substitute.For<ILogger<Constraints>>());
        silo.AddService(_telemetry);
        silo.AddService(TimeProvider.System);
        _grain = await silo.CreateGrainAsync<Constraints>(new ConstraintsKey("store"));
    }

    async Task Because()
    {
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Constraints);
        await _grain.Register([new ClosedStreamConstraintDefinition()]);
        await _grain.Register([new ClosedStreamConstraintDefinition()]);
    }

    [Fact] void should_count_the_application() => _telemetry.Received(1).Outcome(RegistrationKind.Constraints, KernelRegistrationOutcome.Applied);
    [Fact] void should_count_the_repeat_as_unchanged() => _telemetry.Received(1).Outcome(RegistrationKind.Constraints, KernelRegistrationOutcome.Unchanged);
}
