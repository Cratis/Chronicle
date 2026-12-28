// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.when_an_evicted_acquisition_completes;

public class and_the_replacement_is_already_published : given.a_pipeline_manager_with_an_evicted_acquisition
{
    IProjectionPipeline? _replacementPipeline;
    IProjectionPipeline? _oldPipeline;
    IProjectionPipeline? _publishedPipeline;

    async Task Because() =>
        (_replacementPipeline, _oldPipeline, _publishedPipeline) = await FinishAcrossEviction(publishReplacementFirst: true);

    [Fact] void should_keep_the_replacement_published() => _publishedPipeline.ShouldBeSame(_replacementPipeline);
    [Fact] void should_not_return_a_pipeline_for_the_superseded_read_model() => _oldPipeline.ShouldBeNull();
}
