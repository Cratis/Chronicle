// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

[PerFactSpecificationLifecycle]
public class and_its_partitions_writes_are_refused : given.a_run_using_the_projection_pipeline
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public async Task should_report_a_refusal_only_if_there_was_no_failure_of_its_own(bool laterRefused, bool interrupted, bool refusalOnly)
    {
        var step = Substitute.For<ICanPerformProjectionPipelineStep>();
#pragma warning disable CA2012 // Configuring a ValueTask-returning substitute
        step.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            context.AddFailedPartition(new FailedPartition(_partition, 7UL) { IsRefusalOnly = true });
            context.AddFailedPartition(new FailedPartition(_partition, 8UL) { IsRefusalOnly = laterRefused });
            if (interrupted)
            {
                throw new InvalidOperationException("handling failed");
            }

            return ValueTask.FromResult(context);
        });
#pragma warning restore CA2012
        UsePipeline(step);

        await Deliver(ObservationOrigin.Live, _event);

        _result.State.ShouldEqual(ObserverSubscriberState.Failed);
        _result.IsRefusalOnly.ShouldEqual(refusalOnly);
    }
}
