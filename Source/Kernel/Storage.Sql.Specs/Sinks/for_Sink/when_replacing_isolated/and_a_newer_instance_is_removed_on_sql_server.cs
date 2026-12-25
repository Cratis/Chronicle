// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_replacing_isolated;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_replacing_isolated;

[Collection(SqlServerCollection.Name)]
public class and_a_newer_instance_is_removed_on_sql_server(SqlServerFixture fixture) : Contract.a_conditional_replacement<SqlServerSinkHarness>(30, true, IsolatedReplaceResult.Superseded, 10)
{
    protected override SqlServerSinkHarness CreateHarness() => new() { Fixture = fixture };
}
