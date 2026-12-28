// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

public abstract class and_no_exactly_once_write_was_made<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    bool _tableExists;
    bool _positionsTableExists;

    Task Establish() => _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL);

    async Task Because()
    {
        await _sink.Remove(ContainerName);
        _tableExists = await TableExists(ContainerName);
        _positionsTableExists = await TableExists(WellKnownTableNames.SinkAppliedPositions);
    }

    [Fact] public void should_leave_the_read_model_table_absent() => _tableExists.ShouldBeFalse();
    [Fact] public void should_leave_the_positions_table_absent() => _positionsTableExists.ShouldBeFalse();
}
