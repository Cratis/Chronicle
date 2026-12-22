// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Schema.for_SinkAppliedPositionSchema.when_validating;

public class and_the_table_is_missing : Specification
{
    readonly string _path = Path.Combine(Path.GetTempPath(), $"chronicle-positions-{Guid.NewGuid():N}.db");
    Exception? _result;

    async Task Because()
    {
        await using var context = new DbContext(new DbContextOptionsBuilder().UseSqlite($"Data Source={_path}").IgnoringManyServiceProviders().Options);
        try
        {
            await SinkAppliedPositionSchema.Validate(context);
        }
        catch (Exception exception)
        {
            _result = exception;
        }
    }

    [Fact] void should_report_the_schema_as_not_current() => _result.ShouldBeOfExactType<SchemaNotCurrent>();
    [Fact] void should_name_the_table() => ((SchemaNotCurrent)_result!).Pending[0].ShouldContain(WellKnownTableNames.SinkAppliedPositions);

    void Destroy()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}
