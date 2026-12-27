// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_getting_container_presence;


[Collection(PostgreSqlCollection.Name)]
public class and_a_long_backup_name_was_shortened_on_postgresql(PostgreSqlFixture fixture) : given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    ContainerPresence _moved;
    ContainerPresence _neverMoved;

    protected override int Length => 63;

    async Task Establish()
    {
        await Write(1);
        await Replay(2, FirstBackup);
    }

    async Task Because()
    {
        _moved = await _sink.GetContainerPresence(FirstBackup);
        _neverMoved = await _sink.GetContainerPresence(SecondBackup);
    }

    [Fact] void should_have_the_one_a_replay_moved_aside() => _moved.ShouldEqual(ContainerPresence.Present);
    [Fact] void should_not_mistake_the_read_model_table_for_another() => _neverMoved.ShouldEqual(ContainerPresence.Missing);
}
