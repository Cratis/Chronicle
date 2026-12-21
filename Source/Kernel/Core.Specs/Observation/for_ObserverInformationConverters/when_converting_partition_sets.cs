// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverInformationConverters;

public class when_converting_partition_sets : Specification
{
    ObserverInformation _populated;
    ObserverInformation _empty;
    ObserverInformation _tooMany;

    void Because()
    {
        var definition = new ObserverDefinition();

        _populated = ObserverInformationConverters.ToObserverInformation(
            definition,
            new ObserverState
            {
                ReplayingPartitions = new HashSet<Key> { Partition("b"), Partition("a") },
                CatchingUpPartitions = new HashSet<Key> { Partition("c") }
            });

        _empty = ObserverInformationConverters.ToObserverInformation(definition, new ObserverState());

        _tooMany = ObserverInformationConverters.ToObserverInformation(
            definition,
            new ObserverState
            {
                CatchingUpPartitions = new HashSet<Key>(Enumerable.Range(0, ObserverInformationConverters.MaxListedPartitions + 5).Select(_ => Partition($"p-{_:D4}")))
            });
    }

    [Fact] void should_list_replaying_partitions_in_key_order() => string.Join(',', _populated.ReplayingPartitions).ShouldEqual("a,b");
    [Fact] void should_count_replaying_partitions() => _populated.ReplayingPartitionCount.ShouldEqual(2);
    [Fact] void should_list_catching_up_partitions() => string.Join(',', _populated.CatchingUpPartitions).ShouldEqual("c");
    [Fact] void should_count_catching_up_partitions() => _populated.CatchingUpPartitionCount.ShouldEqual(1);
    [Fact] void should_list_nothing_when_there_are_none() => (_empty.ReplayingPartitions.Any() || _empty.CatchingUpPartitions.Any()).ShouldBeFalse();
    [Fact] void should_count_zero_when_there_are_none() => (_empty.ReplayingPartitionCount + _empty.CatchingUpPartitionCount).ShouldEqual(0);
    [Fact] void should_limit_the_list_when_there_are_many() => _tooMany.CatchingUpPartitions.Count().ShouldEqual(ObserverInformationConverters.MaxListedPartitions);
    [Fact] void should_still_report_the_full_count_when_there_are_many() => _tooMany.CatchingUpPartitionCount.ShouldEqual(ObserverInformationConverters.MaxListedPartitions + 5);

    static Key Partition(string value) => new(value, ArrayIndexers.NoIndexers);
}
