// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

[PerFactSpecificationLifecycle]
public class and_a_failed_replay_admission_is_retried : given.a_subscriber_that_has_handled_an_event
{
    ProjectionReplayHandler _handler;
    ProjectionCatchupHandler _catchup;
    ObserverDetails _details;
    ReplayContext _context;

    void Establish()
    {
        var job = Guid.NewGuid();
        _details = new(new(_key.ObserverId, _key.EventStore, _key.Namespace, _key.EventSequenceId), ObserverType.Projection) { ReplayJobId = job };
        var type = new ReadModelType(_readModel.Identifier, _readModel.LatestGeneration);
        _context = new(type, _readModel.ContainerName, "before-replay", DateTimeOffset.UtcNow) { ReplayJobId = job };
        var contexts = _storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).ReplayContexts;
        contexts.Establish(type, _readModel.ContainerName, job).Returns(_context);
        contexts.TryGet(_readModel.Identifier).Returns(_context);
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IReadModelReplayManager>(Arg.Any<string>()).Returns(Substitute.For<IReadModelReplayManager>());
        _handler = new(_engineProjections, grainFactory, _storage, _pipelines, Options.Create(new ChronicleOptions()), NullLogger<ProjectionReplayHandler>.Instance);
        _catchup = new(_engineProjections, _pipelines, grainFactory, NullLogger<ProjectionCatchupHandler>.Instance);
        _pipelines.TryGetFor(_key.EventStore, _key.Namespace, _key.ObserverId, out Arg.Any<ProjectionPipelineBinding?>()).Returns(call =>
        {
            call[3] = new ProjectionPipelineBinding(_projection, _cachedPipeline);
            return true;
        });
    }

    [Fact]
    public async Task should_retry_begin_without_waiting_for_the_job_to_close()
    {
        _cachedPipeline.BeginReplay(_context).Returns(Task.FromException(new TimeoutException()), Task.CompletedTask);

        var first = await _handler.BeginReplayFor(_details);
        var retry = await _handler.BeginReplayFor(_details);

        (first.IsSuccess, retry.IsSuccess).ShouldEqual((false, true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_allow_live_delivery_after_admission_fails(bool resume)
    {
        var failed = Task.FromException(new TimeoutException());
        _cachedPipeline.BeginReplay(_context).Returns(failed);
        _cachedPipeline.ResumeReplay(_context).Returns(failed);

        var admission = resume ? await _handler.ResumeReplayFor(_details) : await _handler.BeginReplayFor(_details);
        var delivery = await Deliver(_nextEvent);

        (admission.IsSuccess, delivery.State).ShouldEqual((false, ObserverSubscriberState.Ok));
        await _cachedPipeline.Received(1).Handle(_nextEvent);
    }

    [Fact]
    public async Task should_admit_a_replacement_job_while_the_previous_owner_is_open()
    {
        var first = await _handler.BeginReplayFor(_details);
        PublishReplacement();
        var replacement = _details with { ReplayJobId = Guid.NewGuid() };
        var context = _context with { ContainerName = _changed.ContainerName, ReplayJobId = replacement.ReplayJobId };
        _storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).ReplayContexts
            .Establish(context.Type, context.ContainerName, replacement.ReplayJobId!.Value).Returns(context);

        var second = await _handler.BeginReplayFor(replacement);
        var page = await _subscriber.OnNextPage([_nextEvent], Replay(replacement));

        (first.IsSuccess, second.IsSuccess, page.State).ShouldEqual((true, true, ObserverSubscriberState.Ok));
        await _changedPipeline.Received(1).Handle(_nextEvent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_route_unrelated_work_normally_and_switch_back_for_the_matching_replay(bool unrelatedReplay)
    {
        (await _handler.BeginReplayFor(_details)).IsSuccess.ShouldBeTrue();
        PublishReplacement();
        var unrelated = unrelatedReplay ? Replay(_details with { ReplayJobId = Guid.NewGuid() }) : new ObserverSubscriberContext(null);

        var ordinary = await _subscriber.OnNextPage([_nextEvent], unrelated);
        var ownerEvent = _nextEvent with { Context = _nextEvent.Context with { SequenceNumber = new EventSequenceNumber(44) } };
        var owned = await _subscriber.OnNextPage([ownerEvent], Replay(_details));

        (ordinary.State, owned.State).ShouldEqual((ObserverSubscriberState.Ok, ObserverSubscriberState.Ok));
        await _changedPipeline.Received(1).Handle(_nextEvent);
        await _cachedPipeline.Received(1).Handle(ownerEvent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_report_a_checkpoint_if_the_other_binding_cannot_flush(bool replay)
    {
        (await _handler.BeginReplayFor(_details)).IsSuccess.ShouldBeTrue();
        PublishReplacement();
        _cachedPipeline.FlushBulk().Returns(new BulkFlushResult(new(Guid.NewGuid()), []));
        _changedPipeline.FlushBulk().Returns(Task.FromException<BulkFlushResult>(new TimeoutException()));
        var checkpoint = _details with { ReplayJobId = null };

        var error = await Catch.Exception(() => replay ? _handler.FlushFor(checkpoint) : _catchup.FlushFor(checkpoint));

        (error is TimeoutException).ShouldBeTrue();
    }

    static ObserverSubscriberContext Replay(ObserverDetails details) => new(null)
    {
        Origin = ObservationOrigin.Replay,
        ReplayEpoch = new(details.ReplayJobId!.Value)
    };

    void PublishReplacement()
    {
        Change();
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _key.ObserverId, out Arg.Any<ProjectionPipelineBinding?>()).Returns(call =>
        {
            call[3] = new ProjectionPipelineBinding(_changedProjection, _changedPipeline);
            return true;
        });
    }
}
