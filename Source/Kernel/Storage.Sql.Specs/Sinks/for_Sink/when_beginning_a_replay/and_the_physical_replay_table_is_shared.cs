// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

public abstract class and_the_physical_replay_table_is_shared(PostgreSqlFixture fixture) : given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    ReadModelDefinition _replaying;
    Exception? _error;
    int? _otherReplayCount;

    protected override int Length => 60;

    protected abstract bool ReplayingLongName { get; }

    async Task Establish()
    {
        var longModel = CreateReadModelDefinition();
        var physicalName = ReplayTableNames.For(DatabaseType.PostgreSql, Container);
        var shortModel = longModel with { Identifier = "short-model", ContainerName = physicalName[ReplayContainerNames.ReplayFor(string.Empty).Length..] };
        _replaying = ReplayingLongName ? longModel : shortModel;
        var other = ReplayingLongName ? shortModel : longModel;
        var otherSink = _sqlHarness.CreateSink(other);
        await otherSink.BeginReplay(ReplayContext() with { ContainerName = other.ContainerName });
        await otherSink.ApplyChanges(_key, ChangesetSettingCountTo(7), 41UL);
        RegisterReadModels(_replaying, other);
        _sink = _sqlHarness.CreateSink(_replaying);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _sink.BeginReplay(ReplayContext() with { ContainerName = _replaying.ContainerName }));
        _otherReplayCount = await StoredCount(ReplayTableNames.For(DatabaseType.PostgreSql, Container));
    }

    [Fact] public void should_refuse_the_replay() => _error.ShouldBeOfExactType<ReplayTableBelongsToAnotherReadModel>();
    [Fact] public void should_keep_the_other_replays_rows() => _otherReplayCount.ShouldEqual(7);
}
