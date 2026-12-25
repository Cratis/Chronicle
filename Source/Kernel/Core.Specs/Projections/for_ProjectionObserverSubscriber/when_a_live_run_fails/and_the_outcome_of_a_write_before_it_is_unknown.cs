// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

[PerFactSpecificationLifecycle]
public class and_the_outcome_of_a_write_before_it_is_unknown : given.a_run_failing_at_its_third_event
{
    ulong _writeOf;

    protected override ProjectionEventContext HandleOnCachedPipeline(AppendedEvent @event)
    {
        var context = base.HandleOnCachedPipeline(@event);
        if (@event == _secondEvent)
        {
            context.AddFailedPartition(new FailedPartition(_partition, _writeOf) { OutcomeUnknown = true });
        }

        return context;
    }

    [Theory]
    [InlineData(2UL, ulong.MaxValue)]
    [InlineData(0UL, 0UL)]
    public async Task should_start_over_at_the_first_event_that_can_be_lost(ulong writeOf, ulong failedAt)
    {
        _writeOf = writeOf;

        await Deliver();

        _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        _result.FailedAt.ShouldEqual((EventSequenceNumber)failedAt);
    }
}
