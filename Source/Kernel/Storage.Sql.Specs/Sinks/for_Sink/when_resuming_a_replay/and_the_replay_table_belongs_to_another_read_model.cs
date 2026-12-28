// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_resuming_a_replay;

public abstract class and_the_replay_table_belongs_to_another_read_model<THarness> : given.a_read_model_whose_replay_table_is_another_read_models<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Exception? _resumeError;
    Exception? _writeError;
    int? _primary;
    int? _victim;

    async Task Because()
    {
        _resumeError = await Catch.Exception(() => _sink.ResumeReplay(ReplayContext()));
        _writeError = await Catch.Exception(() => _sink.ApplyChanges(_key, ChangesetSettingCountTo(42), 42UL));
        _primary = await PrimaryCount();
        _victim = await VictimCount();
    }

    [Fact] public void should_refuse_the_resume() => _resumeError.ShouldBeOfExactType<ReplayTableBelongsToAnotherReadModel>();
    [Fact] public void should_refuse_the_replay_write() => _writeError.ShouldBeOfExactType<ReplayNotAdmitted>();
    [Fact] public void should_not_write_to_the_primary() => _primary.ShouldEqual(1);
    [Fact] public void should_not_write_to_the_other_read_model() => _victim.ShouldEqual(7);
    [Fact] public void should_read_the_registered_read_models_once() => _registeredReads.ShouldEqual(1);
}
