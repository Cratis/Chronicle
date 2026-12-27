// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types;

public class and_no_type_is_registered : given.a_wildcard_replay
{
    Task Because() => PerformStep();

    [Fact] void should_read_the_events_with_one_cursor() => _ranges.Count.ShouldEqual(1);
}
