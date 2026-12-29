// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Patches;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.when_applying_up;

public class and_the_registration_fails : given.a_recount_patch
{
    Exception? _exception;

    void Establish() => _kernelProjections.DiscoverAndRegister(_eventStore).Returns(Task.FromException(new InvalidOperationException("not ready")));

    async Task Because() => _exception = await Cratis.Specifications.Catch.Exception(_patch.Up);

    [Fact] void should_leave_the_patch_pending() => _exception.ShouldBeOfExactType<EventStatisticsRecountNotStarted>();
    [Fact] void should_name_the_event_store() => _exception!.Message.ShouldContain(_eventStore.Value);
    [Fact] void should_not_replay_with_the_previous_definition() => _observer.DidNotReceive().Replay();
}
