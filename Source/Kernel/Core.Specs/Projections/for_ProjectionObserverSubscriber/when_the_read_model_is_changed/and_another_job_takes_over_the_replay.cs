// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

[PerFactSpecificationLifecycle]
public class and_another_job_takes_over_the_replay : given.a_replay_with_a_changed_destination
{
    ObserverDetails _successor;

    async Task Establish()
    {
        _successor = _replay with { ReplayJobId = Guid.NewGuid() };
        (await _handler.BeginReplayFor(_replay)).IsSuccess.ShouldBeTrue();
        await ChangeReadModel();
    }

    [Fact]
    public async Task should_use_the_changed_read_model_for_every_later_replay()
    {
        _ownerSink.FailsToDrain = true;
        var abandoned = await _handler.AbandonReplayFor(_replay);
        _ownerSink.FailsToDrain = false;

        var taken = await _handler.BeginReplayFor(_successor);
        var ended = await _handler.EndReplayFor(_successor);
        var later = await _handler.BeginReplayFor(_replay with { ReplayJobId = Guid.NewGuid() });

        (abandoned.IsSuccess, taken.IsSuccess, ended.IsSuccess, later.IsSuccess).ShouldEqual((false, true, true, true));
        (_ownerSink.Begins, _replacementSink.Begins).ShouldEqual((1, 2));
    }

    [Fact]
    public async Task should_use_the_changed_read_model_when_the_replay_context_was_first_unavailable()
    {
        var namespaceStorage = _storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace);
        var unavailable = Substitute.For<IReplayContexts>();
        unavailable.Establish(Arg.Any<ReadModelType>(), Arg.Any<ReadModelContainerName>(), Arg.Any<Guid>())
            .Returns(Task.FromException<ReplayContext>(new TimeoutException()));
        namespaceStorage.ReplayContexts.Returns(unavailable);
        var first = await _handler.BeginReplayFor(_successor);
        namespaceStorage.ReplayContexts.Returns(_replayContexts);

        var retry = await _handler.BeginReplayFor(_successor);

        (first.IsSuccess, retry.IsSuccess).ShouldEqual((false, true));
        (_ownerSink.Begins, _replacementSink.Begins).ShouldEqual((1, 1));
    }

    [Fact]
    public async Task should_wait_for_the_old_replay_to_be_drained()
    {
        await Deliver("half-rebuilt", 42);
        _ownerSink.FailsToDrain = true;
        var first = await _handler.BeginReplayFor(_successor);
        var beginsWhileOpen = _replacementSink.Begins;
        _ownerSink.FailsToDrain = false;

        var retry = await _handler.BeginReplayFor(_successor);

        (first.IsSuccess, beginsWhileOpen, retry.IsSuccess, _replacementSink.Begins).ShouldEqual((false, 0, true, 1));
        (await _ownerSink.FindInPrimaryOrDefault(_key.EventSourceId)).ShouldBeNull();
    }

    [Fact]
    public async Task should_not_resume_while_the_old_replay_is_open()
    {
        await _replayContexts.Establish(new(_replacement.Identifier, _replacement.LatestGeneration), _replacement.ContainerName, _successor.ReplayJobId!.Value);

        var resumed = await _handler.ResumeReplayFor(_successor);
        var begun = await _handler.BeginReplayFor(_successor);

        (resumed.IsSuccess, begun.IsSuccess, _replacementSink.Begins).ShouldEqual((false, true, 1));
    }
}
