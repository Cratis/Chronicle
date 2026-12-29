// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_flushing_the_writes_before_it_throws : given.a_run_failing_at_its_third_event
{
    void Establish() => _cachedPipeline.FlushBulk().Returns(Task.FromException<BulkFlushResult>(new InvalidOperationException("flush failed")));

    Task Because() => Deliver();

    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_name_a_handled_event() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_original_error() => _result.ExceptionMessages.ShouldContain("boom");
}
