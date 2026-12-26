// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class cannot_be_saved : a_partition_with_replay_requests
{
    readonly faultable_observer_state_storage _faultable = new();

    public cannot_be_saved() => _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_only_the_work_that_was_already_saved(bool replacesAnEqualRequest)
    {
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        if (replacesAnEqualRequest)
        {
            await _observer.ReplayPartition(_partition);
            await Complete(0);
            await Complete(1, handledAll: false);
        }

        var previous = _faultable.Persisted!.PartitionRepairs?.Single();
        _faultable.FailNextWrite(new InvalidOperationException("storage unavailable"));

        (await Catch.Exception(() => _observer.ReplayPartition(_partition))).ShouldBeOfExactType<InvalidOperationException>();

        if (!replacesAnEqualRequest) await Complete(0);
        await _observer.RunWatchdogAsync();
        var repairs = (await _observer.GetState()).PartitionRepairs;
        if (previous is null) repairs.ShouldBeNull();
        else repairs!.Single().ShouldEqual(previous);
        _starts.Count.ShouldEqual(replacesAnEqualRequest ? 2 : 1);
    }
}
