// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

[Collection(PostgreSqlCollection.Name)]
public class and_deleting_the_positions_fails_on_postgresql(PostgreSqlFixture fixture) : and_deleting_the_positions_fails<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarnessWithInterceptor(IInterceptor interceptor) => new() { Fixture = fixture, Interceptors = [interceptor] };
}
