// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Grpc.Core;
using ReadModelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels;

public class when_registering_times_of_day_as_text_before_every_silo_supports_it : given.all_dependencies
{
    IReadModelsManager _manager;

    void Establish()
    {
        var boundary = ClusterReleaseBoundary.TimesOfDayAsText;
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(new SemanticVersion(boundary.Major, boundary.Minor - 1, 0), 1), (boundary, 1)], 0, 0));
        _service = CreateService(Substitute.For<IReadModelSinkProvenance>(), releases);
        _manager = Substitute.For<IReadModelsManager>();
        _grainFactory.GetGrain<IReadModelsManager>(Arg.Any<string>()).Returns(_manager);

        // An earlier silo drops the choice, so it finds the definition equal to the one it has.
        _manager.IsUnchanged(Arg.Any<IEnumerable<ReadModelDefinition>>()).Returns(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_refuse_it_with_the_reason(bool many)
    {
        var definition = _readModelDefinition.ToContract();
        definition.TimesOfDay = TimeOfDayFormat.Text;

        var refusal = (RpcException)await Catch.Exception(() => many
            ? _service.RegisterMany(new RegisterManyRequest { EventStore = "application", ReadModels = [definition] })
            : _service.RegisterSingle(new RegisterSingleRequest { EventStore = "application", ReadModel = definition }));

        refusal.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
        refusal.Status.Detail.ShouldContain(definition.Type.Identifier);
        await _manager.DidNotReceive().Register(Arg.Any<IEnumerable<ReadModelDefinition>>());
        await _manager.DidNotReceive().RegisterSingle(Arg.Any<ReadModelDefinition>());
    }

    [Fact]
    async Task should_still_accept_a_read_model_without_the_choice()
    {
        var exception = await Catch.Exception(() => _service.RegisterMany(new RegisterManyRequest { EventStore = "application", ReadModels = [_readModelDefinition.ToContract()] }));

        exception.ShouldBeNull();
    }
}
