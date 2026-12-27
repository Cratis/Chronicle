// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_flushing_replay;

public class and_the_definition_changed_with_writes_waiting : given.a_replay_with_writes_waiting_in_a_replaced_sink
{
    async Task Because() => await _handler.FlushReplayFor(_observerDetails);

    [Fact] void should_send_the_waiting_writes() => _waitingWritesSent.ShouldBeTrue();
}
