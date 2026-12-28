// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

public abstract class and_the_replay_table_belongs_to_another_read_model<THarness> : given.a_read_model_whose_replay_table_is_another_read_models<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Exception? _error;
    int? _primary;
    int? _victim;

    async Task Because()
    {
        _error = await Catch.Exception(() => _sink.BeginReplay(ReplayContext()));
        _primary = await PrimaryCount();
        _victim = await VictimCount();
    }

    [Fact] public void should_refuse_the_replay() => _error.ShouldBeOfExactType<ReplayTableBelongsToAnotherReadModel>();
    [Fact] public void should_keep_the_other_read_models_rows() => _victim.ShouldEqual(7);
    [Fact] public void should_keep_the_primary() => _primary.ShouldEqual(1);
    [Fact] public void should_read_the_registered_read_models_once() => _registeredReads.ShouldEqual(1);
}
