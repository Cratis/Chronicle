// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_the_reducer_removes_the_read_model : given.a_partition_with_a_wrong_read_model
{
    void Establish() => _removesAt = 4UL;

    async Task Because()
    {
        await Fold(EventSequenceNumber.Unavailable, 1, 2);
        await Fold(2UL, 4);
        await Commit(4, _bound);
    }

    [Fact] void should_remove_the_stored_read_model() => StoredCount.ShouldBeNull();
    [Fact] Task should_notify_about_a_removed_read_model() => NotifiedOnceAbout(ReadModelChangeType.Removed);
}
