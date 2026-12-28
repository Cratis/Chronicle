// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline;

public class when_a_conflicting_attempt_drained_a_failure : given.a_pipeline_whose_write_conflicts
{
    static readonly FailedPartition _drainedFailure = new((Key)"another-partition", 7UL);
    ProjectionEventContext _result;

    protected override FailedPartition FailureDrainedByFirstAttempt => _drainedFailure;

    async Task Because() => _result = await _pipeline.Handle(SomeEvent());

    [Fact] void should_return_the_failure_drained_by_the_conflicting_attempt() => _result.FailedPartitions.ShouldEqual([_drainedFailure]);
}
