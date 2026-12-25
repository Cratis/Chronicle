// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_replay_start_can_not_be_recorded : given.a_reducer_partition_whose_replay_can_report_again
{
    Exception _error;

    void Establish() => _eventStoreNamespaceStorage.FailedPartitions
        .Save(_observerId, Arg.Any<FailedPartitions>())
        .Returns(Task.FromException(new TimeoutException()));

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(async () => await StartLaterReplay(replacesReadModel: true));

    [Fact] void should_fail_the_request() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_not_start_a_job() => _started.ShouldBeNull();
    [Fact] void should_not_hold_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_keep_the_unsaved_start() => ReplayStartMarks.ShouldEqual(0);
}
