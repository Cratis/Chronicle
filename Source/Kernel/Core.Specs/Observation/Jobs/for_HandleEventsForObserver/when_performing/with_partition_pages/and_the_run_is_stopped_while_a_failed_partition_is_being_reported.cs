// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_the_run_is_stopped_while_a_failed_partition_is_being_reported : given.a_partition_page_job_step
{
    Catch<JobStepResult> _result;

    void Establish() => _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(_ =>
        {
            _jobStep.Run!.Close();
            return new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"module"] = ObserverSubscriberResult.Ok(3UL),
                [(Key)"feature"] = ObserverSubscriberResult.Failed(2UL, "boom")
            });
        });

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_end_the_step_as_cancelled() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_not_report_the_partition_as_failed() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(0);
}
