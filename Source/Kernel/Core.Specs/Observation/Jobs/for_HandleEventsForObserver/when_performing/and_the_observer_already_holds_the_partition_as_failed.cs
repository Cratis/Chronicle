// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.


namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// The observer accepted the report, so its recovery covers every event the step leaves behind.
/// </summary>
public class and_the_observer_already_holds_the_partition_as_failed : given.a_deferred_partition
{
    void Establish()
    {
        _deferredPartitions.Add("module");
        _storedFailedPartitions.Defer("module", _deferral with { ResumeFrom = 1UL });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_complete_the_step() => _result.Match(result => !result.TryGetError(out _), _ => false).ShouldBeTrue();
    [Fact] void should_only_leave_the_deferred_partition_to_the_recovery() => DeliveriesAsText().ShouldEqual("module:1|feature:2");
}
