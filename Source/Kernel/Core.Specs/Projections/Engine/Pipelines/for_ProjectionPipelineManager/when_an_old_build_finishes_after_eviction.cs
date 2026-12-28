// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_an_old_build_finishes_after_eviction : given.a_pipeline_manager
{
    IProjectionPipeline _replacement;
    IProjectionPipeline _result;
    IProjection _fresh;

    async Task Establish()
    {
        var held = new TaskCompletionSource<ISink>();
        _storage.GetEventStore(_store).GetNamespace(_namespace).Sinks.GetFor(_projection.ReadModel).Returns(held.Task, Task.FromResult(_sink));
        var oldBuild = _manager.GetFor(_store, _namespace, _projection);
        _manager.EvictFor(_store, _namespace, _projection.Identifier);
        var identifier = _projection.Identifier;
        var eventSequenceId = _projection.EventSequenceId;
        var readModel = _projection.ReadModel;
        _fresh = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _fresh.Identifier.Returns(identifier);
        _fresh.EventSequenceId.Returns(eventSequenceId);
        _fresh.ReadModel.Returns(readModel);
        _fresh.DefinitionFingerprint.Returns("fresh");
        _fresh.FencedGlobalIneligibilityReason.Returns((string?)null);
        _replacement = await _manager.GetFor(_store, _namespace, _fresh);
        held.SetResult(_sink);
        await Catch.Exception(() => oldBuild);
    }

    async Task Because() => _result = await _manager.GetFor(_store, _namespace, _fresh);

    [Fact] void should_keep_the_replacement_pipeline() => _result.ShouldBeSame(_replacement);
}
