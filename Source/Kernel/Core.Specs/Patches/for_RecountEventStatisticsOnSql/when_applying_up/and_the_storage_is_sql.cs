// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.when_applying_up;

public class and_the_storage_is_sql : given.a_recount_patch
{
    async Task Because() => await _patch.Up();

    [Fact] void should_register_the_corrected_definition_before_replaying() => _calls.ShouldEqual(["register", "replay"]);
    [Fact] void should_replay_the_statistics_observer_of_the_namespace() => _observer.Received(1).Replay();
}
