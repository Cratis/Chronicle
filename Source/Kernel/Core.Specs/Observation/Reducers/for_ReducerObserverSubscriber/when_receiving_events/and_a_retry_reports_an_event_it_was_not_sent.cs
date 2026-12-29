// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

public class and_a_retry_reports_an_event_it_was_not_sent : given.a_dispatching_subscriber
{
    ObserverSubscriberResult _result;
    ObserverSubscriberResult _pipelineResult;

    void Establish()
    {
        _context = _context with { Origin = ObservationOrigin.Retry };
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>()).Returns(async call =>
        {
            var result = await call.Arg<ReducerDelegate>()(call.Arg<ReducerContext>().Events, null);
            _pipelineResult = result.ObserverResult;
            return null;
        });
    }

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(42)], _context);
        _completion.SetResult(new(ObserverSubscriberResult.Ok(43UL), new ExpandoObject()));
        _result = await delivery;
    }

    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_return_a_failure_to_the_pipeline_instead_of_a_result_it_can_write() => _pipelineResult.State.ShouldEqual(ObserverSubscriberState.Failed);
}
