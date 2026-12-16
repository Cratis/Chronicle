// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateConverters;

public class when_round_tripping_a_partitionless_passed_range : Specification
{
    readonly PassedPartitionJobRange _range = new(null, 100UL, 104UL);
    Observation.ObserverState _state;

    void Because() => _state = new Observation.ObserverState
    {
        Identifier = "observer",
        PassedByPartitionJobs = [_range]
    }.ToSql().ToKernel();

    [Fact] void should_preserve_the_passed_range_without_a_partition() => _state.PassedByPartitionJobs!.ShouldContainOnly(_range);
}
