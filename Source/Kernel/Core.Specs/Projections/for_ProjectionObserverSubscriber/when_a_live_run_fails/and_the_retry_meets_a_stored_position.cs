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
    [InlineData(ObservationOrigin.Retry, 12, false, true)]
    [InlineData(ObservationOrigin.Retry, 12, true, true)]
    [InlineData(ObservationOrigin.Retry, 10, false, false)]
    [InlineData(ObservationOrigin.Retry, null, false, false)]
    [InlineData(ObservationOrigin.Live, 12, false, false)]
    public async Task should_only_refuse_a_failed_retry_when_the_row_is_newer(ObservationOrigin origin, int? storedPosition, bool queued, bool refused)
    {
        _projection.IsEventSourceKeyed.Returns(true);
        _sink.GetLastHandledPosition(_partition).Returns(storedPosition is { } position ? LastHandledPosition.At((ulong)position) : LastHandledPosition.NoRow);
        _sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(queued || storedPosition is null ? SinkWriteResult.Applied([]) : SinkWriteResult.Superseded);
        var change = Substitute.For<ICanPerformProjectionPipelineStep>();
        change.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
            changeset.HasChanges.Returns(true);
            changeset.Changes.Returns([]);
            changeset.CurrentState.Returns(new ExpandoObject());
            return ValueTask.FromResult(call.Arg<ProjectionEventContext>() with { Key = _partition, Changeset = changeset });
        });
        var save = new SaveChanges(_sink, _changesets, true, NullLogger<SaveChanges>.Instance);
        var pipeline = new ProjectionPipeline(_projection, _sink, _changesets, new ObjectComparer(), [change, save], new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(), NullLogger<ProjectionPipeline>.Instance, () => Task.CompletedTask);
        _pipelines.GetFor(_key.EventStore, _key.Namespace, _projection).Returns(pipeline);
        await _subscriber.OnProjectionDefinitionsChanged(_definition);

        await Deliver(origin, _event);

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
        }
    }
}
