// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

[PerFactSpecificationLifecycle]
public class and_an_earlier_session_was_left_open : given.a_replay_with_a_changed_destination
{
    [Fact]
    public async Task should_use_the_changed_read_model_after_a_replay_that_could_not_be_opened()
    {
        _ownerSink.FailsToBegin = true;
        var first = await _handler.BeginReplayFor(_replay);
        _ownerSink.FailsToBegin = false;
        await ChangeReadModel();

        var next = await _handler.BeginReplayFor(_replay with { ReplayJobId = Guid.NewGuid() });

        (first.IsSuccess, next.IsSuccess).ShouldEqual((false, true));
        (_ownerSink.Begins, _replacementSink.Begins).ShouldEqual((1, 1));
    }

    [Fact]
    public async Task should_use_the_changed_read_model_after_a_bulk_window_that_was_never_closed()
    {
        var binding = await _manager.GetBindingFor(_key.EventStore, _key.Namespace, _projection);
        await binding.Pipeline.BeginBulk();
        await ChangeReadModel();

        var begun = await _handler.BeginReplayFor(_replay);

        begun.IsSuccess.ShouldBeTrue();
        (_ownerSink.Begins, _replacementSink.Begins, binding.Pipeline.IsPinned()).ShouldEqual((0, 1, false));
    }

    [Fact]
    public async Task should_not_wait_for_the_observer_when_that_bulk_window_reports_failed_partitions()
    {
        // The observer waits for the replay to begin, so it cannot answer before that.
        var observer = Substitute.For<IObserver>();
        observer.PartitionsFailed(Arg.Any<IReadOnlyCollection<Storage.Sinks.FailedPartition>>()).Returns(new TaskCompletionSource().Task);
        _grainFactory.GetGrain<IObserver>(Arg.Any<string>(), Arg.Any<string?>()).Returns(observer);
        _ownerSink.FailuresWhenDrained = [new((Key)"first", 1UL), new((Key)"second", 2UL)];
        var binding = await _manager.GetBindingFor(_key.EventStore, _key.Namespace, _projection);
        await binding.Pipeline.BeginBulk();
        await ChangeReadModel();

        var begun = await _handler.BeginReplayFor(_replay).WaitAsync(_timeout, TimeProvider.System);

        begun.IsSuccess.ShouldBeTrue();
        (_ownerSink.Drains, _replacementSink.Begins, binding.Pipeline.IsPinned()).ShouldEqual((1, 1, false));
    }
}
