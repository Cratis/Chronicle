// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

public abstract class and_an_interrupted_replay_begins_again<THarness> : given.a_read_model_with_a_failing_position_deletion<THarness>
    where THarness : ISqlSinkHarness, new()
{
    ReplayContext _replay;
    ISink _newSink;
    int? _interruptedCount;
    SinkWriteResult _first;
    SinkWriteResult _second;

    [Fact] public void should_keep_the_interrupted_replay_row_until_the_restart() => _interruptedCount.ShouldEqual(2);
    [Fact] public void should_apply_the_first_event_again() => _first.IsSuperseded.ShouldBeFalse();
    [Fact] public void should_apply_the_second_event_again() => _second.IsSuperseded.ShouldBeFalse();

    async Task Establish()
    {
        _replay = ReplayContext();
        await _sink.BeginReplay(_replay);
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(2), 11UL, SinkWriteMode.ExactlyOnce);

        FailAfterDeletingAppliedPosition();
        var error = await Catch.Exception(() => _sink.BeginReplay(_replay));
        ReferenceEquals(error, RebuildFailure).ShouldBeTrue();
        _newSink = _sqlHarness.CreateSink(CreateReadModelDefinition());
    }

    async Task Because()
    {
        _interruptedCount = await CurrentCountOrNull();
        await _newSink.BeginReplay(_replay);
        _first = await _newSink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
        _second = await _newSink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 11UL, SinkWriteMode.ExactlyOnce);
    }
}
