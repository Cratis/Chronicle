// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionsManager.when_getting_current;

public class and_only_the_read_model_changed : given.a_manager_with_shared_definitions
{
    IProjection _previous;
    ReadModelDefinition _changedReadModel;

    async Task Establish()
    {
        await _manager.Register(_eventStore, [_firstDefinition], [_firstReadModelDefinition], [_namespace]);
        _manager.TryGet(_eventStore, _namespace, _firstDefinition.Identifier, out _previous);

        _changedReadModel = _firstReadModelDefinition with { ContainerName = "AnotherContainer" };
        var readModel = Substitute.For<IReadModel>();
        readModel.GetDefinition().Returns(_changedReadModel);
        _grainFactory.GetGrain<IReadModel>(new ReadModelGrainKey(_firstDefinition.ReadModel, _eventStore)).Returns(readModel);
        _projectionFactory.ClearReceivedCalls();
    }

    async Task Because() => _result = await _manager.GetCurrent(_eventStore, _namespace, _firstDefinition.Identifier);

    [Fact] void should_not_reuse_the_projection_for_the_previous_read_model() => _result.ShouldNotBeSame(_previous);
    [Fact] void should_build_the_projection_for_the_changed_read_model() => _projectionFactory.Received(1).Create(_eventStore, _namespace, _firstDefinition, _changedReadModel);
}
