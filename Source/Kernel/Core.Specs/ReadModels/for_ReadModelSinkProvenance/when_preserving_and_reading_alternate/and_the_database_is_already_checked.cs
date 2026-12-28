// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance.when_preserving_and_reading_alternate;

public class and_the_database_is_already_checked : given.alternating_preserves_and_reads
{
    Task Establish() => Marker(EventStoreNamespaceName.Default).CompleteInventory(false);

    Task Because() => Alternate();

    [Fact] void should_share_one_inventory_between_the_callers_that_waited() => _inventories.Count.ShouldEqual(2);
}
