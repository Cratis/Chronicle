// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_getting_container_presence;


public class and_the_replay_was_empty : given.an_accumulating_sql_read_model<SqlSinkHarness>
{
    ContainerPresence _presence;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        await _sink.BeginReplay(ReplayContext());
        await _sink.EndReplay(ReplayContext());
    }

    async Task Because() => _presence = await _sink.GetContainerPresence(ReplayContext().RevertContainerName);

    [Fact] void should_have_no_revert_container() => _presence.ShouldEqual(ContainerPresence.Missing);
}
