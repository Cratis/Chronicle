// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails.given;

public class a_run_with_repeated_partition_failures : a_run_using_the_projection_pipeline
{
    protected static readonly Key _failingPartition = (Key)"another-partition";
    protected static readonly FailedPartition _earliestFailure = new(_failingPartition, 7UL) { Reason = "earlier write" };
    int _attempt;

    protected virtual bool Interrupted => false;

    protected virtual bool FencedRetry => false;

    void Establish()
    {
        var indexedPartition = _failingPartition with { ArrayIndexers = new([new(PropertyPath.Root.AddArrayIndex("children"), new("id"), "child")]) };
        var later = new FailedPartition(indexedPartition, 8UL) { Reason = "later write", OutcomeUnknown = true };
        _projection.SupportsFencedGlobalWrites.Returns(FencedRetry);
        var step = Substitute.For<ICanPerformProjectionPipelineStep>();
#pragma warning disable CA2012 // Configuring the substitute; the ValueTask is the stubbed call, not an operation to await
        step.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            if (++_attempt == 1)
            {
                context.AddFailedPartition(later);
                if (FencedRetry)
                {
                    throw new SinkWriteConflictException(_failingPartition);
                }
            }

            context.AddFailedPartition(_earliestFailure);
            context.AddFailedPartition(_earliestFailure);
            if (Interrupted)
            {
                throw new InvalidOperationException("handling failed");
            }

            return ValueTask.FromResult(context);
        });
#pragma warning restore CA2012
        UsePipeline(step);
    }
}
