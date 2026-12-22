// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_reporting_a_failed_slice_times_out : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 2 };
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        _answer = (events, call) => Task.FromResult(call == 1
            ? ObserverSubscriberResult.Ok(events[^1])
            : ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "failed"));
        _observer.PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling)
            .Returns(Task.FromException(new TimeoutException()));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10), EventOfSize(20), EventOfSize(30));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_preserve_the_handled_prefix() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_preserve_the_position_of_the_failed_event() => _progress.TransientFailure!.FailedAt.ShouldEqual((EventSequenceNumber)20UL);
}
