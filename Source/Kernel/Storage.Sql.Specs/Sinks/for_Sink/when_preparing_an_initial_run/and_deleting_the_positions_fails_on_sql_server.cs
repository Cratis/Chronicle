// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

[Collection(SqlServerCollection.Name)]
public class and_deleting_the_positions_fails_on_sql_server(SqlServerFixture fixture) : and_deleting_the_positions_fails<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateHarnessWithInterceptor(IInterceptor interceptor) => new() { Fixture = fixture, Interceptors = [interceptor] };
}
