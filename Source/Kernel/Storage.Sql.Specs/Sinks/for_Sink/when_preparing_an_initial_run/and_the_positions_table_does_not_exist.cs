// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

public abstract class and_the_positions_table_does_not_exist<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Exception? _error;
    int? _count;

    [Fact] public void should_prepare_the_initial_run() => _error.ShouldBeNull();
    [Fact] public void should_clear_the_read_model_row() => _count.ShouldBeNull();

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.Always);
        (await TableExists(WellKnownTableNames.SinkAppliedPositions)).ShouldBeFalse();
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _sink.PrepareInitialRun());
        _count = await CurrentCountOrNull();
    }
}
