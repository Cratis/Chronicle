// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(PostgreSqlCollection.Name)]
public class and_a_long_backup_name_without_a_table_truncates_to_the_live_table_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _live;

    protected override int Length => 63;

    Task Establish() => Write(5);

    async Task Because()
    {
        await _sink.Remove(FirstBackup);
        _live = await TableExists(Container) ? await LiveCount() : null;
    }

    [Fact] void should_keep_the_live_documents() => _live.ShouldEqual(5);
}
