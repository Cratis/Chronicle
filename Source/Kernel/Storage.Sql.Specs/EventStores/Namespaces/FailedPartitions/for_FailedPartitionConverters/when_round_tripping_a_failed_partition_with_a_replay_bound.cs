// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionConverters;

public class when_round_tripping_a_failed_partition_with_a_replay_bound : Specification
{
    Concepts.Observation.FailedPartition _bounded;
    Concepts.Observation.FailedPartition _unbounded;

    void Because()
    {
        _bounded = new Concepts.Observation.FailedPartition { Partition = "failed-partition", ReplayUpTo = 50UL }.ToEntity().ToFailedPartition();
        _unbounded = new Concepts.Observation.FailedPartition { Partition = "failed-partition" }.ToEntity().ToFailedPartition();
    }

    [Fact] void should_keep_the_bound() => _bounded.ReplayUpTo.ShouldEqual(new Concepts.Events.EventSequenceNumber(50UL));
    [Fact] void should_keep_an_absent_bound_absent() => _unbounded.ReplayUpTo.ShouldBeNull();
}
