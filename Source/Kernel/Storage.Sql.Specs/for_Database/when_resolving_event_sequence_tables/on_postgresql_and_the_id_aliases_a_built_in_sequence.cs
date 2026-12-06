// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_event_sequence_tables;

/// <summary>
/// PostgreSQL truncates identifiers to 63 bytes, so a long inbox id with a different tail names the same table.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class on_postgresql_and_the_id_aliases_a_built_in_sequence(PostgreSqlFixture fixture) : given.a_postgresql_database(fixture)
{
    string _connection;
    string _before;
    string _after;
    Exception _alias;

    void Establish() => Store = new string('s', 70);

    async Task Because()
    {
        await using (var ns = await Database.Namespace(Store, Namespace))
        {
            _connection = ns.DbContext.Database.GetConnectionString()!;
        }

        _before = await Catalog(_connection);
        _alias = await Catch.Exception(async () =>
        {
            await using var table = await Database.EventSequenceTable(Store, Namespace, $"inbox-{Store}x");
        });
        _after = await Catalog(_connection);
    }

    [Fact] void should_refuse_the_alias() => _alias.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_not_create_or_migrate_any_table() => _after.ShouldEqual(_before);
}
