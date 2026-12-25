// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_the_delivery_does_not_ask_for_a_rebuild : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _result;

    async Task Because() => _result = await DeliverWithoutRebuild(3);

    [Fact] void should_not_confirm_a_rebuild() => _result.Rebuild.ShouldEqual(PartitionRebuildAnswer.NotConfirmed);
    [Fact] void should_fold_onto_the_stored_read_model() => StoredCount.ShouldEqual(WrongCount + 1);
    [Fact] Task should_notify() => Notified(1);
}
