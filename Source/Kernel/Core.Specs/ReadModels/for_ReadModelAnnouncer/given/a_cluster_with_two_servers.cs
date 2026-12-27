// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.Registry;

using IProjectionsManager = Cratis.Chronicle.Projections.IProjectionsManager;

namespace Cratis.Chronicle.ReadModels.for_ReadModelAnnouncer.given;

public class a_cluster_with_two_servers : Specification
{
    protected static readonly EventStoreName _eventStore = "some-event-store";
    protected static readonly SiloAddress _firstServer = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    protected static readonly SiloAddress _secondServer = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);
    protected IProjectionsService _firstService;
    protected IProjectionsService _secondService;
    protected IProjectionsManager _projections;
    protected ReadModelAnnouncer _announcer;
    protected IEnumerable<UnansweredAnnouncement> _unanswered;

    void Establish()
    {
        _firstService = Substitute.For<IProjectionsService>();
        _secondService = Substitute.For<IProjectionsService>();
        _firstService.Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>()).Returns(Result<ProjectionRegistrationError>.Success());
        _secondService.Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>()).Returns(Result<ProjectionRegistrationError>.Success());
        var services = Substitute.For<IProjectionsServiceOnSilo>();
        services.Get(_firstServer).Returns(_firstService);
        services.Get(_secondServer).Returns(_secondService);

        var management = Substitute.For<IManagementGrain>();
        management.GetHosts(true).Returns(new Dictionary<SiloAddress, SiloStatus>
        {
            [_firstServer] = SiloStatus.Active,
            [_secondServer] = SiloStatus.Active
        });
        _projections = Substitute.For<IProjectionsManager>();
        _projections.GetProjectionDefinitions().Returns(
        [
            for_ReadModelsManager.given.a_read_models_manager.ProjectionTargeting("orders-projection", "orders"),
            for_ReadModelsManager.given.a_read_models_manager.ProjectionTargeting("invoices-projection", "invoices")
        ]);
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IManagementGrain>(Arg.Any<long>(), Arg.Any<string>()).Returns(management);
        grainFactory.GetGrain<IProjectionsManager>(_eventStore.Value, Arg.Any<string>()).Returns(_projections);

        var pipelines = new ResiliencePipelineRegistry<string>();
        pipelines.TryAddBuilder(ProjectionsServiceClient.ResiliencePipelineKey, (_, _) => { });
        _announcer = new(grainFactory, services, pipelines, NullLogger<ReadModelAnnouncer>.Instance);
    }
}
