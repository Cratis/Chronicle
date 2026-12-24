// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(PostgreSqlCollection.Name)]
public class and_the_first_exactly_once_write_commits_while_the_read_model_is_rebuilt_on_postgresql(PostgreSqlFixture fixture) : and_the_first_exactly_once_write_commits_while_the_read_model_is_rebuilt<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
