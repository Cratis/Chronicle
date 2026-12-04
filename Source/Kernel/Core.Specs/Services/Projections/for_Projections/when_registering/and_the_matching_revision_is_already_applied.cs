// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Storage.Registrations;
using RegistrationKind = Cratis.Chronicle.Registrations.Telemetry.RegistrationKind;

namespace Cratis.Chronicle.Services.Projections.for_Projections.when_registering;

public class and_the_matching_revision_is_already_applied : Specification
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    Chronicle.Projections.IProjectionsManager _projectionsManager;
    Projections _service;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        _projectionsManager = Substitute.For<Chronicle.Projections.IProjectionsManager>();
        grainFactory.GetGrain<Chronicle.Projections.IProjectionsManager>(Arg.Any<string>()).Returns(_projectionsManager);
        var inbox = Substitute.For<IRegistrationInbox>();
        inbox.AcceptProjections(Arg.Any<string>(), Arg.Any<IEnumerable<Concepts.Projections.Definitions.ProjectionDefinition>>(), Arg.Any<Concepts.Projections.ProjectionOwner?>(), Arg.Any<string?>(), Arg.Any<string?>())
            .Returns(new RegistrationAcceptance(4, RegistrationIntentState.Applied));
        grainFactory.GetGrain<IRegistrationInbox>(Arg.Any<string>()).Returns(inbox);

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

    Task Because() => _service.Register(new RegisterRequest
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
    });

    [Fact] void should_count_the_answer_as_unchanged() => _telemetry.Received(1).Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Unchanged);
    [Fact] void should_not_count_the_revision_as_pending() => _telemetry.DidNotReceive().Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.AcceptedPending);
    [Fact] void should_not_reapply_the_revision() => _projectionsManager.ReceivedCalls().ShouldBeEmpty();
}
