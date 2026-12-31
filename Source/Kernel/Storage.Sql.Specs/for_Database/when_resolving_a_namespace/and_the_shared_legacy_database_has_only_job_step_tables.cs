// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_a_namespace;

[Collection(PostgreSqlCollection.Name)]
public class and_the_shared_legacy_database_has_only_job_step_tables(PostgreSqlFixture fixture) : given.a_postgresql_database(fixture)
{
    readonly Dictionary<string, Exception> _errors = [];

    async Task Because()
    {
        var stores = new Dictionary<string, string>
        {
            [WellKnownTableNames.JobStepEvidence] = new string('e', 90),
            [WellKnownTableNames.JobStepDispatch] = new string('d', 90),
            [WellKnownTableNames.JobDispatchExecutions] = new string('x', 90)
        };

        foreach (var (table, store) in stores)
        {
            Store = store;
            var legacy = LogicalStoreName[..63];
            await SeedStore(Store);
            await CreateLegacyDatabase(legacy);
            await Execute(ConnectionFor(legacy), $"CREATE TABLE \"{table}\" (\"Id\" int); INSERT INTO \"{table}\" VALUES (1)");
            _errors[table] = await Catch.Exception(async () =>
            {
                await using var scope = await Database.Namespace(Store, Namespace);
            });
        }
    }

    [Fact] void should_require_an_operator_binding_for_step_evidence() => _errors[WellKnownTableNames.JobStepEvidence].ShouldBeOfExactType<DatabaseOwnershipUnresolved>();
    [Fact] void should_require_an_operator_binding_for_step_dispatches() => _errors[WellKnownTableNames.JobStepDispatch].ShouldBeOfExactType<DatabaseOwnershipUnresolved>();
    [Fact] void should_require_an_operator_binding_for_dispatch_executions() => _errors[WellKnownTableNames.JobDispatchExecutions].ShouldBeOfExactType<DatabaseOwnershipUnresolved>();
}
