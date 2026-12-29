// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Constraints.for_ConstraintReindexObligationsMigration;

public class when_adding_constraint_reindex_obligations : Specification
{
    string _id;
    Type _context;
    MigrationOperation[] _operations;

    void Because()
    {
        var migration = new Migrations.v19_277_0 { ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite" };
        _id = typeof(Migrations.v19_277_0).GetCustomAttribute<MigrationAttribute>()!.Id;
        _context = typeof(Migrations.v19_277_0).GetCustomAttribute<DbContextAttribute>()!.ContextType;
        _operations = [.. migration.UpOperations];
    }

    CreateTableOperation Table => (CreateTableOperation)_operations.Single();

    [Fact] void should_name_the_release() => _id.ShouldEqual("ES-v19_277_0");
    [Fact] void should_bind_the_event_store_context() => _context.ShouldEqual(typeof(EventStoreDbContext));
    [Fact] void should_add_only_the_obligations_table() => Table.Name.ShouldEqual(WellKnownTableNames.ConstraintReindexObligations);
    [Fact] void should_have_a_column_for_every_property_of_the_row() => Table.Columns.Select(_ => _.Name).ShouldContainOnly(typeof(ConstraintReindexObligationEntry).GetProperties().Select(_ => _.Name));
}
