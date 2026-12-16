// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_passed_partition_job_ranges : Specification
{
    readonly PassedPartitionJobRange[] _ranges = [new("partition", 12UL, 15UL), new(null, 1UL, 10UL)];
    KernelObserverState _roundTripped;

    void Because()
    {
        var state = new KernelObserverState { Identifier = "observer", PassedByPartitionJobs = _ranges };
        _roundTripped = BsonSerializer.Deserialize<ObserverState>(state.ToMongoDB().ToBson()).ToKernel();
    }

    [Fact] void should_restore_both_partition_specific_and_merged_ranges() => _roundTripped.PassedByPartitionJobs!.ShouldContainOnly(_ranges);
}
