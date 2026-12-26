// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_projection_stores_a_changeset;

public class and_changeset_storage_is_on : given.a_changeset_storage_with_the_setting
{
    protected override bool StoresChangesets => true;

    async Task Because() => _error = await Catch.Exception(() => _changesets.Save(
        "orders",
        new Key("1", ArrayIndexers.NoIndexers),
        new EventType("order-placed", EventTypeGeneration.First),
        EventSequenceNumber.First,
        CorrelationId.New(),
        _changeset));

    [Fact] void should_store_it_in_the_namespace_database() => _error.ShouldBeOfExactType<DatabaseWasUsed>();
}
