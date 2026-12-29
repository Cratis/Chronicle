// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_removing_the_read_model_fails : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [];
        _sinkOfTheStep = Substitute.For<ISink>();
        _sinkOfTheStep.SupportsIsolatedReplace.Returns(true);
        _sinkOfTheStep.GetLastHandledPosition(Partition).Returns(LastHandledPosition.At(2UL));
        _sinkOfTheStep.ReplaceIsolated(Partition, null, Arg.Any<EventSequenceNumber>()).Returns(Task.FromException<IsolatedReplaceResult>(new InvalidOperationException()));
    }

    Task Because() => Perform();

    [Fact] void should_keep_the_stored_read_model() => StoredCount.ShouldEqual(WrongCount);
    [Fact] Task should_record_the_failure_at_the_start_of_the_range() => ReportedFailureAtTheStart();
}
