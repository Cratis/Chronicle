// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types;

public class and_a_type_is_registered_before_the_first_batch : given.a_wildcard_replay
{
    void Establish() => _registerOnBatch = 1;

    Task Because() => PerformStep();

    [Fact] void should_reopen_at_the_start_of_the_step() => _ranges[1].Start.ShouldEqual(_performState.StartEventSequenceNumber);
}
