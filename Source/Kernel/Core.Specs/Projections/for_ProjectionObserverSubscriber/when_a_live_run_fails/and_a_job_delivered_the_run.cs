// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

/// <summary>A job flushes its own window, and the sink hands out each failed write only once.</summary>
[PerFactSpecificationLifecycle]
public class and_a_job_delivered_the_run : given.a_run_failing_at_its_third_event
{
    [Theory]
    [InlineData(ObservationOrigin.CatchUp)]
    [InlineData(ObservationOrigin.Replay)]
    [InlineData(ObservationOrigin.Retry)]
    public async Task should_leave_flushing_to_the_job(ObservationOrigin origin)
    {
        await Deliver(origin);

        await _cachedPipeline.DidNotReceive().FlushBulk();
        _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)2UL);
    }
}
