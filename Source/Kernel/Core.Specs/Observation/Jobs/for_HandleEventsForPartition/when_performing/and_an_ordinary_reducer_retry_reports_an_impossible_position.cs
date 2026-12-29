// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_ordinary_reducer_retry_reports_an_impossible_position : given.an_ordinary_failed_partition_retry
{
    bool _stepFailed;

    async Task Establish()
    {
        await PrepareReducerRetry(hasStoredState: false);
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = 2;
        var subscriber = await ActivateReducerSubscriber(new(ObserverSubscriberResult.Ok(_failedAt.Next()), state));
        _reducerDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because()
    {
        var performed = await _jobStep.InvokePerformStep(_stateStorage.State);
        _stepFailed = performed.TryGetResult(out var result) && result!.TryGetError(out _);
    }

    [Fact] Task should_report_a_handling_failure_at_the_event_that_was_retried() => _observer.Received(1).PartitionFailed(
        _partition,
        _failedAt,
        Arg.Is<IEnumerable<string>>(messages => messages.Any(message => message.Contains(_failedAt.Next().Value.ToString(CultureInfo.InvariantCulture)))),
        Arg.Any<string>(),
        FailureKind.Handling);

    [Fact] void should_not_complete_the_retry_as_recovered()
    {
        _stepFailed.ShouldBeTrue();
        _observer.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IObserver.FailedPartitionRecovered)).ShouldBeEmpty();
    }

    [Fact] async Task should_not_write_the_read_model() => (await _sink.FindOrDefault(_partition)).ShouldBeNull();
}
