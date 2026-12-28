// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

[PerFactSpecificationLifecycle]
public class and_a_failed_replay_admission_is_retried : given.a_subscriber_that_has_handled_an_event
{
    ProjectionReplayHandler _handler;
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
    public async Task should_allow_live_delivery_after_the_first_cleanup_attempt_failed(bool resume)
    {
        var failed = Task.FromException(new TimeoutException());
        _cachedPipeline.BeginReplay(_context).Returns(failed);
        _cachedPipeline.ResumeReplay(_context).Returns(failed);
        _cachedPipeline.LeaveReplay().Returns(failed, Task.CompletedTask);

        var admission = resume ? await _handler.ResumeReplayFor(_details) : await _handler.BeginReplayFor(_details);
        var delivery = await Deliver(_nextEvent);

        (admission.IsSuccess, delivery.State).ShouldEqual((false, ObserverSubscriberState.Ok));
        await _cachedPipeline.Received(1).Handle(_nextEvent);
    }
}
