// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Occurrences.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Occurrences.for_OccurrenceMigrations;

public class when_indexing_lease_expiry : Specification
{
    CreateIndexOperation _index;

    void Because() => _index = new v20_0_6 { ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite" }.UpOperations.OfType<CreateIndexOperation>().Single();

    [Fact] void should_index_the_occurrences_table() => _index.Table.ShouldEqual(WellKnownTableNames.Occurrences);
    [Fact] void should_index_state_then_expiry() => _index.Columns.SequenceEqual(["State", "Expiry"]).ShouldBeTrue();
}
