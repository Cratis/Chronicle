// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Storage.Registrations;
using RegistrationKind = Cratis.Chronicle.Registrations.Telemetry.RegistrationKind;

namespace Cratis.Chronicle.Services.Projections.for_Projections.when_registering;

public class and_it_is_accepted_asynchronously : Specification
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    IRegistrationInbox _inbox;
    Projections _service;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        var projectionsManager = Substitute.For<Chronicle.Projections.IProjectionsManager>();
        grainFactory.GetGrain<Chronicle.Projections.IProjectionsManager>(Arg.Any<string>()).Returns(projectionsManager);
        _inbox = Substitute.For<IRegistrationInbox>();
        _inbox.AcceptProjections(Arg.Any<string>(), Arg.Any<IEnumerable<Concepts.Projections.Definitions.ProjectionDefinition>>(), Arg.Any<Concepts.Projections.ProjectionOwner?>(), Arg.Any<string?>(), Arg.Any<string?>())
            .Returns(new RegistrationAcceptance(4, RegistrationIntentState.Pending));
        grainFactory.GetGrain<IRegistrationInbox>(Arg.Any<string>()).Returns(_inbox);

        _service = new Projections(
            grainFactory,
            Substitute.For<IExpandoObjectConverter>(),
            Cratis.Chronicle.Events.for_PublicEventContentRedactor.given.header_events.Options,
            Substitute.For<ILanguageService>(),
            Substitute.For<IServiceProvider>(),
            Substitute.For<Chronicle.ReadModels.IReadModelsCompliance>(),
            Substitute.For<ILocalSiloDetails>(),
            AllowingConnectionOwnership.Create(),
            Microsoft.Extensions.Options.Options.Create(new Cratis.Chronicle.Configuration.ChronicleOptions()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Projections>.Instance,
            NamespaceCasingContext.Create(),
            _telemetry);
    }

    async Task Because() => _ = await Catch.Exception(() => _service.Register(new RegisterRequest
    {
        EventStore = "event-store",
        Owner = ProjectionOwner.Server,
        Projections =
        [
            new ProjectionDefinition
            {
                EventSequenceId = "default",
                Identifier = "EmployeeListProjection",
                ReadModel = "EmployeeList",
                InitialModelState = "{}",
                All = new FromEveryDefinition()
            }
        ]
    }));

    [Fact] void should_count_one_request_with_one_definition() => _telemetry.Received(1).Received(RegistrationKind.Projections, 1);
    [Fact] void should_count_one_answer() => _telemetry.Received(1).Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.AcceptedPending);
    [Fact] void should_measure_admission() =>
        _telemetry.Received(1).Phase(RegistrationKind.Projections, RegistrationTelemetry.PhaseName.Admitting, Arg.Any<TimeSpan>());
}
