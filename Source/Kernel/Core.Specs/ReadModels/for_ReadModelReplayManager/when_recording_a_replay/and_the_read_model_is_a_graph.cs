// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.when_recording_a_replay;


public class and_the_read_model_is_a_graph : given.a_read_model_replay_manager
{
    protected override SinkTypeId SinkType => WellKnownSinkTypes.Neo4j;

    Task Because() => _manager.Replayed("some-observer", ReplayStartedAt(0));

    [Fact] async Task should_not_record_it() => (await _manager.GetOccurrences()).ShouldBeEmpty();
    [Fact] void should_not_ask_for_a_sink() => _sinks.DidNotReceiveWithAnyArgs().GetWithoutProvisioning(default!);
}
