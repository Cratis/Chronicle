// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_counting_successful_observations : given.a_partition_page_job_step
{
    given.ObservationCounter _observations;

    protected override void ConfigureBeforeActivation() => _observations = new(_silo);

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    void Destroy() => _observations.Dispose();

    [Fact] void should_count_each_partition_once() => _observations.Total.ShouldEqual(2);
}
