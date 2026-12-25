// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer;

public class and_a_page_has_a_partition_without_stored_state : given.a_subscriber_over_protected_state
{
    const string NewPartition = "person-2";
    ObserverPageResult _result;
    string _savedValues;

    void Establish()
    {
        _protected.FailAtTheFence();
        _whenTheClientReduces = _protected.Recover;
    }

    async Task Because()
    {
        _result = await _subscriber.OnNextPartitions(
            [
                new(Partition, [CreateEvent(Partition, 5UL)]),
                new(NewPartition, [CreateEvent(NewPartition, 6UL)])
            ],
            Context());
        _savedValues = await _protected.ReleasedAsJson(_sink.Collection[NewPartition]);
    }

    [Fact] void should_only_reduce_the_partition_that_needs_no_key() => _operations.Select(_ => _.Partition.Value).ShouldContainOnly(NewPartition);
    [Fact] void should_keep_the_stored_values_of_the_held_partition() => StoredFor(Partition).ShouldEqual(_storedBefore);
    [Fact] void should_fail_the_held_partition_for_the_unavailable_content() => _result.Results[Partition].Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] void should_handle_the_other_partition() => _result.Results[NewPartition].State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_save_the_other_partition() => _savedValues.ShouldEqual(_protected.AsJson(Suspended(NewValues())));
}
