// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(PostgreSqlCollection.Name)]
public class when_applying_changes_exactly_once_on_postgresql(PostgreSqlFixture fixture) : when_applying_changes_exactly_once<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
