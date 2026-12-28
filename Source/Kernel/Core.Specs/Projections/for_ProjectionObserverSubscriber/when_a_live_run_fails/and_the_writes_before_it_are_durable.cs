// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_the_writes_before_it_are_durable : given.a_run_failing_at_its_third_event
{
    Task Because() => Deliver();

    [Fact] void should_flush_after_the_failing_event() => Received.InOrder(() =>
    {
        _cachedPipeline.Handle(_thirdEvent);
        _cachedPipeline.FlushBulk();
    });
    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_name_the_last_handled_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_leave_the_position_to_the_observer() => _result.FailedAt.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_report_the_cause() => _result.ExceptionMessages.ShouldContain("boom");
}
