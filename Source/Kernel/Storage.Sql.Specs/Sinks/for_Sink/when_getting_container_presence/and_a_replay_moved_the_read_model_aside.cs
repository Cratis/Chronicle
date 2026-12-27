// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_getting_container_presence;


public class and_a_replay_moved_the_read_model_aside : given.an_accumulating_sql_read_model<SqlSinkHarness>
{
    ContainerPresence _afterReplay;
    ContainerPresence _afterRemoval;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        await _sink.BeginReplay(ReplayContext());
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(2), 42UL);
        await _sink.EndReplay(ReplayContext());
    }

    async Task Because()
    {
        _afterReplay = await _sink.GetContainerPresence(ReplayContext().RevertContainerName);
        await _sink.Remove(ReplayContext().RevertContainerName);
        _afterRemoval = await _sink.GetContainerPresence(ReplayContext().RevertContainerName);
    }

    [Fact] void should_have_the_revert_container() => _afterReplay.ShouldEqual(ContainerPresence.Present);
    [Fact] void should_not_have_it_once_it_is_removed() => _afterRemoval.ShouldEqual(ContainerPresence.Missing);
}
