// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_short_name_shares_a_physical_replay_table_on_postgresql(PostgreSqlFixture fixture) : and_the_physical_replay_table_is_shared(fixture)
{
    protected override bool ReplayingLongName => false;
}
