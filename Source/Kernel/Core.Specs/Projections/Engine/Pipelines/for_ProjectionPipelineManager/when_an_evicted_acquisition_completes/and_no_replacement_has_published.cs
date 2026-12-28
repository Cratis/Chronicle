// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.when_an_evicted_acquisition_completes;

public class and_no_replacement_has_published : given.a_pipeline_manager_with_an_evicted_acquisition
{
    IProjectionPipeline? _publishedPipeline;

    async Task Because() => (_, _, _publishedPipeline) = await FinishAcrossEviction(publishReplacementFirst: false);

    [Fact] void should_leave_the_evicted_key_without_a_binding() => _publishedPipeline.ShouldBeNull();
}
