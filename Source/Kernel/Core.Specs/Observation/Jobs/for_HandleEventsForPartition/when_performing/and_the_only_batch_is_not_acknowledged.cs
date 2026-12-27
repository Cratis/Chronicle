// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

[PerFactSpecificationLifecycle]
public class and_the_only_batch_is_not_acknowledged : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(EventObservationState.Replay, ObserverSubscriberState.None)]
    [InlineData(EventObservationState.None, ObserverSubscriberState.None)]
    [InlineData(EventObservationState.None, (ObserverSubscriberState)99)]
    public async Task should_fail_without_passing_the_batch(EventObservationState observationState, ObserverSubscriberState answer)
    {
        _performState.EventObservationState = observationState;
        _answer = (_, _) => Task.FromResult(new ObserverSubscriberResult(answer, EventSequenceNumber.Unavailable, [], string.Empty));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10));

        var result = await _jobStep.InvokePerformStep(_performState);

        result.TryGetResult(out var stepResult).ShouldBeTrue();
        (stepResult.TryGetError(out var error) && !error.Cancelled).ShouldBeTrue();
        var progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
        progress.LastHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        progress.LastScannedEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        await _observer.Received(1).PartitionFailed(
            _performState.Partition, new(10), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    }
}
