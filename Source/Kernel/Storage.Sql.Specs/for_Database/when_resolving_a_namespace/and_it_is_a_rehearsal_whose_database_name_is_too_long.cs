// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_a_namespace;

[Collection(PostgreSqlCollection.Name)]
public class and_it_is_a_rehearsal_whose_database_name_is_too_long(PostgreSqlFixture fixture) : given.a_postgresql_database(fixture)
{
    string _namespaceDatabase;
    string _rehearsalDatabase;
    string[] _pending;

    void Establish() => Store = new string('s', 60);

    async Task Because()
    {
        await using (var main = await Database.Namespace(Store, Namespace))
        {
            _namespaceDatabase = main.DbContext.Database.GetDbConnection().Database;
        }

        await using var rehearsal = await Database.Namespace(Store, BranchScope.ForRehearsal(Namespace, "Staging").ScopedNamespace.Value);
        _rehearsalDatabase = rehearsal.DbContext.Database.GetDbConnection().Database;
        _pending = (await rehearsal.DbContext.Database.GetPendingMigrationsAsync()).ToArray();
    }

    [Fact] void should_give_the_rehearsal_a_database_of_its_own() => _rehearsalDatabase.ShouldNotEqual(_namespaceDatabase);
    [Fact] void should_keep_the_rehearsal_s_suffix_whole() => _rehearsalDatabase.EndsWith("~staging", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_fit_postgresql_s_limit() => Encoding.UTF8.GetByteCount(_rehearsalDatabase).ShouldBeLessThanOrEqual(63);
    [Fact] void should_run_every_namespace_migration_in_it() => _pending.ShouldBeEmpty();
}
