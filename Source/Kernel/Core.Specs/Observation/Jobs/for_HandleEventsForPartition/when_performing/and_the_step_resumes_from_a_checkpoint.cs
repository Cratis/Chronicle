// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_step_resumes_from_a_checkpoint : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;

    void Establish()
    {
        _performState.LastSuccessfullyHandledEventSequenceNumber = 10UL;
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(20));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        stepResult.TryGetError(out _).ShouldBeFalse();
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_handle_the_remaining_event() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)20UL);
    [Fact] void should_not_prove_coverage_of_the_whole_range() => _progress.AllReadEventsAcknowledged.ShouldBeFalse();
}
