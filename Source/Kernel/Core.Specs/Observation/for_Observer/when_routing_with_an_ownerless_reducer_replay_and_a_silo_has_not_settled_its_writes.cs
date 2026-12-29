// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_a_silo_has_not_settled_its_writes : given.an_observer_with_an_ownerless_partition_replay
{
    readonly TaskCompletionSource _settleRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _readBeforeSettled;

    void Establish()
    {
        _observerServiceClient.SettleWritesFor(Arg.Any<ObserverDetails>(), Arg.Any<Key>()).Returns(_ =>
        {
            _settleRequested.TrySetResult();
            return _settled.Task;
        });
        _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(_ =>
        {
            _readBeforeSettled |= !_settled.Task.IsCompleted;
            return Task.FromResult(LastHandledPosition.At(45UL));
        });
    }

    async Task Because()
    {
        var repair = RouteAndRepair();
        await Task.WhenAny(repair, _settleRequested.Task);
        _settled.SetResult();
        await repair;
    }

    [Fact] void should_not_read_the_read_model_before_every_silo_has_settled() => _readBeforeSettled.ShouldBeFalse();
    [Fact] void should_read_the_read_model_afterwards() => _sink.Received(1).GetLastHandledPosition(_partition);
}
