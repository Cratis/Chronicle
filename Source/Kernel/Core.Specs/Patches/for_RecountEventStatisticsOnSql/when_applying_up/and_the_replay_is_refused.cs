// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Patches;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.when_applying_up;

public class and_the_replay_is_refused : given.a_recount_patch
{
    Exception? _exception;

    void Establish() => _observer.Replay().Returns(Task.FromException<JobId>(new InvalidOperationException("replay refused")));

    async Task Because() => _exception = await Cratis.Specifications.Catch.Exception(_patch.Up);

    [Fact] void should_leave_the_patch_pending() => _exception.ShouldBeOfExactType<EventStatisticsRecountNotStarted>();
    [Fact] void should_name_the_namespace() => _exception!.Message.ShouldContain(_namespace.Value);
}
