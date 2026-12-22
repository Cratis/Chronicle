// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_rejecting;

public class a_page : given.a_reducer_dispatcher
{
    Task _seeded;
    readonly List<ReducerResult> _rejected = [];

    void Establish()
    {
        _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
            .Returns(new ReduceResult(new State("cached"), 7, [], string.Empty));
        _seeded = _dispatcher.Dispatch(_handler, PageWith(("first", null, [6]), ("second", null, [7])), "ns", _ => true);
    }

    async Task Because()
    {
        await _seeded;
        _dispatcher.Reject(_handler, PageWith(("first", null, [8]), ("second", null, [9])), DeliveryRejection.QueueFull, _rejected.Add);

        var unchanged = PageWith(("first", null, [8]), ("second", null, [9]));
        foreach (var partition in unchanged.Partitions)
        {
            partition.InitialStateUnchanged = true;
        }
        await _dispatcher.Dispatch(_handler, unchanged, "ns", Publish);
    }

    [Fact] void should_publish_one_result_for_the_delivery() => _rejected.Select(_ => _.DeliveryId).ShouldEqual([42UL]);
    [Fact] void should_defer_each_partition_without_advancing_it() => _rejected.Single().Partitions
        .Select(_ => (_.Partition, _.State, _.RetryAfterMilliseconds, _.LastSuccessfulObservation))
        .ShouldEqual([("first", ObservationState.Deferred, 1000UL, EventSequenceNumber.Unavailable.Value), ("second", ObservationState.Deferred, 1000UL, EventSequenceNumber.Unavailable.Value)]);
    [Fact] void should_no_longer_have_cached_state_for_either_partition() => _published.Single().Partitions
        .Select(_ => (_.Partition, _.State)).ShouldEqual([("first", ObservationState.Failed), ("second", ObservationState.Failed)]);
    [Fact] async Task should_only_invoke_the_handler_to_seed_the_cache() => await _handler.Received(2)
        .OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>());
}
