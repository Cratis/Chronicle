// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

public class and_an_interrupted_replay_begins_again_on_sqlite : and_an_interrupted_replay_begins_again<SqlSinkHarness>
{
    protected override SqlSinkHarness CreateHarnessWithInterceptor(IInterceptor interceptor) => new() { Interceptors = [interceptor] };
}
