// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

public abstract class and_the_replay_table_belongs_to_another_read_model<THarness> : for_Sink.given.a_read_model_whose_replay_table_is_another_read_models<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Exception? _error;
    int? _primary;
    int? _victim;
    bool _revertExists;

    async Task Because()
    {
        var context = ReplayContext();
        _error = await Catch.Exception(() => _sink.EndReplay(context));
        _primary = await PrimaryCount();
        _victim = await TableExists(VictimTable) ? await VictimCount() : null;
        _revertExists = await TableExists(context.RevertContainerName);
    }

    [Fact] public void should_refuse_the_promotion() => _error.ShouldBeOfExactType<ReplayTableBelongsToAnotherReadModel>();
    [Fact] public void should_keep_the_other_read_models_table() => _victim.ShouldEqual(7);
    [Fact] public void should_keep_the_primary() => _primary.ShouldEqual(1);
    [Fact] public void should_not_create_the_revert_table() => _revertExists.ShouldBeFalse();
    [Fact] public void should_read_the_registered_read_models_once() => _registeredReads.ShouldEqual(1);
}
