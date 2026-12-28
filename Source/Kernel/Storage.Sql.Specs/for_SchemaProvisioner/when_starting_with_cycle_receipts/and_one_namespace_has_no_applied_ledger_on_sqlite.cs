// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Schema;

namespace Cratis.Chronicle.Storage.Sql.for_SchemaProvisioner.when_starting_with_cycle_receipts;

public class and_one_namespace_has_no_applied_ledger_on_sqlite : given.provisioned_namespaces
{
    void Establish() => Execute(_receiptDatabase, $"DROP TABLE {WellKnownTableNames.SinkAppliedPositions}");

    [Fact]
    public async Task should_refuse_to_start_without_creating_the_ledger()
    {
        var failure = await Catch.Exception(() => Start());

        failure.ShouldBeOfExactType<SchemaNotCurrent>();
        Scalar(_receiptDatabase, $"SELECT COUNT(*) FROM sqlite_master WHERE name = '{WellKnownTableNames.SinkAppliedPositions}'").ShouldEqual(0);
    }
}
