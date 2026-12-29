// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Microsoft.Data.Sqlite;

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public class when_matching_children_with_unreadable_tenants_on_sqlite : Contract.with_unreadable_tenants<SqlSinkHarness>
{
    protected override async Task<(string Tenant, string Name)[]> ReadChildren()
    {
        await using var connection = new SqliteConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT children FROM parents WHERE id = 'root'";
        using var children = JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
        return children.RootElement.EnumerateArray()
            .Select(child => (child.GetProperty("key").GetProperty("tenant").GetString()!, child.GetProperty("name").GetString()!))
            .ToArray();
    }
}
