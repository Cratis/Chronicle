// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.given;

public class a_pipeline_manager_with_an_evicted_acquisition : a_pipeline_manager
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _oldSinkRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ISink> _releaseOldSink = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IProjection _replacement = null!;

    void Establish()
    {
        var oldReadModel = new ReadModelDefinition(
            "the-model",
            "old-container",
            "The model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new() },
            []);
        var replacementReadModel = oldReadModel with { ContainerName = "replacement-container" };
        _projection.ReadModel.Returns(oldReadModel);

        var identifier = _projection.Identifier;
        var eventSequenceId = _projection.EventSequenceId;
        var fingerprint = _projection.DefinitionFingerprint;
        _replacement = Substitute.For<IProjection>();
        _replacement.Identifier.Returns(identifier);
        _replacement.EventSequenceId.Returns(eventSequenceId);
        _replacement.Scope.Returns(ProjectionScope.Namespaced);
        _replacement.DefinitionFingerprint.Returns(fingerprint);
        _replacement.ReadModel.Returns(replacementReadModel);

        var sinks = _storage.GetEventStore(_store).GetNamespace(_namespace).Sinks;
        sinks.GetFor(replacementReadModel).Returns(Substitute.For<ISink>());
        sinks.GetFor(oldReadModel).Returns(_ =>
        {
            _oldSinkRequested.TrySetResult();
            return _releaseOldSink.Task;
        });
    }

    protected async Task<(IProjectionPipeline? Replacement, IProjectionPipeline? Acquired, IProjectionPipeline? Published)> FinishAcrossEviction(bool publishReplacementFirst)
    {
        var oldAcquisition = ObserveOldAcquisition();
        Task<IProjectionPipeline>? replacementAcquisition = null;
        try
        {
            await _oldSinkRequested.Task.WaitAsync(_deadline, TimeProvider.System);

            // A is still waiting for its sink, so eviction has no existing binding to remove.
            _manager.EvictFor(_store, _namespace, _projection.Identifier);
            IProjectionPipeline? replacement = null;
            if (publishReplacementFirst)
            {
                replacementAcquisition = _manager.GetFor(_store, _namespace, _replacement);
                replacement = await replacementAcquisition.WaitAsync(_deadline, TimeProvider.System);
            }

            _releaseOldSink.TrySetResult(_sink);
            var acquired = await oldAcquisition.WaitAsync(_deadline, TimeProvider.System);
            var published = _manager.TryGetFor(_store, _namespace, _projection.Identifier, out var binding)
                ? binding.Pipeline
                : null;
            return (replacement, acquired, published);
        }
        finally
        {
            _oldSinkRequested.TrySetCanceled();
            _releaseOldSink.TrySetResult(_sink);
            // Drain both acquisitions without replacing a failure already reported by the action.
            await Task.WhenAll(
                oldAcquisition,
                replacementAcquisition is { } pending ? Catch.Exception(() => pending) : Task.CompletedTask)
                .WaitAsync(_deadline, TimeProvider.System);
        }
    }

    async Task<IProjectionPipeline?> ObserveOldAcquisition()
    {
        IProjectionPipeline? acquired = null;
        // Capture a refused acquisition, not the deadline used by the test to await it.
        await Catch.Exception(async () =>
        {
            acquired = await _manager.GetFor(_store, _namespace, _projection);
        });
        return acquired;
    }
}
