// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.Migrations;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.for_MigrationReleaseOrder;

public class when_ordering_the_canonical_parent_key_migration : Specification
{
    [Fact]
    public void should_run_after_the_previous_release()
    {
        var identifier = typeof(v19_208_2).GetCustomAttributes(typeof(MigrationAttribute), false).Cast<MigrationAttribute>().Single().Id;
        var ordered = new[] { identifier, "NS-ProjectionFutures-v19_37_8", "NS-Any-v19_208_1" }.Order(MigrationReleaseOrder.Instance).ToArray();
        ordered.ShouldEqual(["NS-ProjectionFutures-v19_37_8", "NS-Any-v19_208_1", "NS-ProjectionFutures-v19_208_2"]);
    }
}
