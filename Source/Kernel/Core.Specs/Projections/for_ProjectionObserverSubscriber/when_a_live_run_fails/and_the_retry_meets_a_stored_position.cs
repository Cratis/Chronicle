// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

[PerFactSpecificationLifecycle]
public class and_the_retry_meets_a_stored_position : given.a_run_using_the_projection_pipeline
{
    [Theory]
    [InlineData(true, 12, false, true)]
    [InlineData(true, 10, false, false)]
    [InlineData(true, null, false, false)]
    [InlineData(null, null, false, false)]
    [InlineData(true, 12, true, false)]
    public async Task should_only_refuse_an_eligible_retry_when_the_saved_position_is_newer(bool? marked, int? storedPosition, bool fenced, bool refused)
    {
        var isInsert = marked == true && storedPosition is null;
        _projection.IsEventSourceKeyed.Returns(true);
        _projection.SupportsFencedGlobalWrites.Returns(fenced);
        _sink.GetLastHandledPosition(_partition).Returns(LastHandledPosition.At(12UL));
        _sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(fenced || storedPosition is null ? SinkWriteResult.Applied([]) : SinkWriteResult.Superseded);
        var change = Substitute.For<ICanPerformProjectionPipelineStep>();
#pragma warning disable CA2012 // NSubstitute captures the configured call; each invocation returns a fresh value task.
        change.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
            changeset.HasChanges.Returns(true);
            changeset.Changes.Returns([]);
            changeset.CurrentState.Returns(new ExpandoObject());
            return ValueTask.FromResult(call.Arg<ProjectionEventContext>() with { Key = _partition, Changeset = changeset, IsNewInstance = isInsert });
        });
#pragma warning restore CA2012
        var save = new SaveChanges(_sink, _changesets, true, NullLogger<SaveChanges>.Instance);
        var pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            _changesets,
            new ObjectComparer(),
            [change, save],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask);
        var binding = new ProjectionPipelineBinding(_projection, pipeline);
        _pipelines.GetBindingFor(_key.EventStore, _key.Namespace, _projection, Arg.Any<Func<bool>>()).Returns(binding);
        await _subscriber.OnProjectionDefinitionsChanged(_definition);

        _result = await _subscriber.OnNext(_partition, [_event], new(null)
        {
            Origin = marked == true ? ObservationOrigin.CatchUp : ObservationOrigin.Retry,
            RetriesFailedPartition = marked,
            RetryPosition = storedPosition is { } position ? (EventSequenceNumber)(ulong)position : null
        });

        await _sink.DidNotReceive().GetLastHandledPosition(Arg.Any<Key>());

        _result.State.ShouldEqual(refused ? ObserverSubscriberState.Failed : ObserverSubscriberState.Ok);
        (EventSequenceNumber, EventSequenceNumber)? expectedRefusal = refused ? (10UL, 12UL) : null;
        _result.RefusedRetry.ShouldEqual(expectedRefusal);
        if (refused)
        {
            await _sink.DidNotReceiveWithAnyArgs().ApplyChangesWithResult(default!, default!, default!, default);
        }
        else
        {
            _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)10UL);
            var unfencedMode = isInsert ? SinkWriteMode.Always : SinkWriteMode.OnlyWhenAdvancingWatermark;
            await _sink.Received(1).ApplyChangesWithResult(
                _partition,
                Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(),
                (EventSequenceNumber)10UL,
                fenced ? SinkWriteMode.FencedGlobal : unfencedMode);
        }
    }
}
