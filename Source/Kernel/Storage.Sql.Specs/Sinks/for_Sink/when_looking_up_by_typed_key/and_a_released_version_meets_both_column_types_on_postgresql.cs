// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_released_version_meets_both_column_types_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_create_the_table_the_later_specs_write_by_hand()
    {
        await Arrange("UTC");
        await Apply(At(Winter), 1, Set("joinId", "G"), AddChild("c1"));
        await CreateTable("handwritten_time_keys", "timestamp without time zone");

        (await Describe("handwritten_time_keys")).ShouldEqual(await Describe("time_keys"));
    }

    [Theory]
    [InlineData("Etc/UTC", "join")]
    [InlineData("Etc/UTC", "child-removal")]
    [InlineData("Europe/Oslo", "join")]
    [InlineData("Europe/Oslo", "child-removal")]
    public async Task should_fail_on_an_instant_key_without_changing_the_row(string zone, string operation)
    {
        await Arrange(zone);
        await CreateTable("time_keys", "timestamp with time zone");
        await Apply(At(Winter), 1, Set("joinId", "G"), AddChild("c1"));
        var before = await Content();
        Change change = operation == "join" ? Join("count", 2) : RemoveChild("c1");

        var error = await Catch.Exception(() => Apply(At(Winter), 2, change));

        error.ShouldNotBeNull();
        (await Content()).ShouldEqual(before);
    }

    Task CreateTable(string name, string dateTimeType) => Execute(
        $"CREATE TABLE {name} (" +
        $"id {dateTimeType} PRIMARY KEY, \"joinId\" text, count integer, " +
        $"at {dateTimeType}, amount numeric, children jsonb, " +
        "\"__lastHandledEventSequenceNumber\" bigint, __initialized boolean NOT NULL DEFAULT TRUE)");

    Task<string> Content() => Query("SELECT string_agg(t::text, ';') FROM time_keys t");

    Task<string> Describe(string table) => Query(
        "SELECT string_agg(concat_ws(' ', column_name, data_type, numeric_precision, numeric_scale, is_nullable, column_default, " +
        "(SELECT constraint_type FROM information_schema.table_constraints JOIN information_schema.key_column_usage USING (constraint_schema, constraint_name) " +
        "WHERE key_column_usage.table_name = columns.table_name AND key_column_usage.column_name = columns.column_name LIMIT 1)), '; ' ORDER BY column_name) " +
        $"FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = '{table}'");

    async Task<string> Query(string sql)
    {
        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Specification-owned statement.
        command.CommandText = sql;
#pragma warning restore CA2100
        return (string)(await command.ExecuteScalarAsync())!;
    }
}
