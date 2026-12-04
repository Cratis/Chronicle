// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Reactive.Threading.Tasks;
using System.Text.Json;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Services.Observation.Reactors.for_Reactors.when_registering;

public class and_the_handshake_is_refused : Specification
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    Reactors _service;

    void Establish() => _service = new Reactors(
        Substitute.For<IGrainFactory>(),
        Substitute.For<IClientReactorSubscriptions>(),
        Substitute.For<IReactorMediator>(),
        Substitute.For<IStorage>(),
        new JsonSerializerOptions(),
        new ActivitySource<Reactors>(),
        Options.Create(new ChronicleOptions()),
        AllowingConnectionOwnership.Create(),
        NullLogger<Reactors>.Instance,
        Substitute.For<IObserverRegistrationGate>(),
        NamespaceCasingContext.Create(),
        NoSiloSupervisor.Instance,
        telemetry: _telemetry);

    async Task Because()
    {
        using var messages = new Subject<ReactorMessage>();
        var observed = _service.Observe(messages).ToTask();
        messages.OnNext(new ReactorMessage(new Contracts.Primitives.OneOf<RegisterReactor, ReactorResult>(new RegisterReactor
        {
            ConnectionId = "connection",
            EventStore = "System",
            Namespace = "namespace",
            Reactor = new ReactorDefinition { ReactorId = "reactor", EventSequenceId = "event-log" }
        })));
        await Catch.Exception(() => observed.WaitAsync(TimeSpan.FromSeconds(3)));
    }

    [Fact] void should_count_the_refusal() => _telemetry.Received(1).Outcome(RegistrationKind.Reactors, KernelRegistrationOutcome.Refused);
    [Fact] void should_not_measure_subscription_establishment() => _telemetry.DidNotReceive().Phase(RegistrationKind.Reactors, RegistrationTelemetry.PhaseName.Subscribing, Arg.Any<TimeSpan>());
}
