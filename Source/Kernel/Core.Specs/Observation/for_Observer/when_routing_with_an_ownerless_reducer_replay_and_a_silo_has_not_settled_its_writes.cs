// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_a_silo_has_not_settled_its_writes : given.an_observer_with_an_ownerless_partition_replay
{
    readonly TaskCompletionSource _settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _readBeforeSettled;

    void Establish() => _observerServiceClient.SettleWritesFor(Arg.Any<ObserverDetails>(), Arg.Any<Key>()).Returns(_settled.Task);

    async Task Because()
    {
        var repair = RouteAndRepair();
        using var window = new CancellationTokenSource();
        await Task.WhenAny(repair, Task.Delay(TimeSpan.FromMilliseconds(200), _timeProvider, window.Token));
        await window.CancelAsync();
        _readBeforeSettled = _sink.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(_sink.GetLastHandledPosition));
        _settled.SetResult();
        await repair;
    }

    [Fact] void should_not_read_the_read_model_before_every_silo_has_settled() => _readBeforeSettled.ShouldBeFalse();
    [Fact] void should_read_the_read_model_afterwards() => _sink.Received(1).GetLastHandledPosition(_partition);
}
