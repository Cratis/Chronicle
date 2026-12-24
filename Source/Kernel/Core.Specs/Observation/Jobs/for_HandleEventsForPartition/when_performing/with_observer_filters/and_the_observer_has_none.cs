// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_observer_filters;

public class and_the_observer_has_none : given.a_performing_job_step_with_observer_filters
{
    protected override ObserverFilters? Filters => null;

    void Establish() => _eventCursor.Current.Returns([CreateEvent(1UL)]);

    Task Because() => PerformStep();

    [Fact] void should_record_that_no_tags_were_applied() => _result.FiltersApplied!.Tags.ShouldBeEmpty();
    [Fact] void should_record_that_no_event_source_type_was_applied() => _result.FiltersApplied!.EventSourceType.ShouldEqual(string.Empty);
    [Fact] void should_record_that_no_event_stream_type_was_applied() => _result.FiltersApplied!.EventStreamType.ShouldEqual(string.Empty);
}
