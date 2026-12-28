// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Projections.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionRegistrantsMigration;

public class when_adding_projection_registrants : Specification
{
    string[] _tables;
    string[] _columns;

    void Because()
    {
        var migration = new v19_262_0_ProjectionRegistrants { ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite" };
        var table = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        _tables = [.. table.Select(_ => _.Name)];
        _columns = [.. table.SelectMany(_ => _.Columns).Select(_ => _.Name)];
    }

    [Fact] void should_add_only_the_projection_registrants_table() => _tables.ShouldContainOnly(WellKnownTableNames.ProjectionRegistrants);
    [Fact] void should_have_a_column_for_every_property_of_the_row() => _columns.ShouldContainOnly(typeof(ProjectionRegistrantRow).GetProperties().Select(_ => _.Name));
}
