// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_instance_is_written_again_on_postgresql(PostgreSqlFixture fixture) : contracts.and_the_instance_is_written_again<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness() => new() { Fixture = fixture };
}
