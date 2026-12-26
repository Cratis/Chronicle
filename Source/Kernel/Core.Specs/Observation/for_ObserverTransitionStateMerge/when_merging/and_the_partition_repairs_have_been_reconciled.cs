// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverTransitionStateMerge.when_merging;

[PerFactSpecificationLifecycle]
public class and_the_partition_repairs_have_been_reconciled : given.a_transition_hook
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_keep_the_latest_repair_snapshot(bool added)
    {
        var repair = new PartitionRepairState("A", PartitionRepairReason.Requested, PartitionRepairScope.Partition,
            new PartitionRepairCoverage(EventSequenceNumber.Max, false, []), OwnershipRevision.None);
        _handed = _handed with { PartitionRepairs = added ? null : [repair] };
        _recorded = _handed with { PartitionRepairs = added ? [repair] : null };
        _returned = _handed;

        ObserverTransitionStateMerge.Merge(_handed, _recorded, _returned).PartitionRepairs.ShouldEqual(_recorded.PartitionRepairs);
    }
}
