// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance.when_preserving_and_reading_alternate;

public class and_the_database_is_not_checked : given.alternating_preserves_and_reads
{
    Task Because() => Alternate();

    [Fact] void should_run_one_inventory_for_each_preserving_caller() => _inventories.Count.ShouldEqual(EventStoreCount);
}
