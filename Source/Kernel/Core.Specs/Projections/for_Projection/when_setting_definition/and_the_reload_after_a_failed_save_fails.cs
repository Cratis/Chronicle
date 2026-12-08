// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_reload_after_a_failed_save_fails : given.a_projection_with_a_failing_definition_save
{
    Exception _failure;

    protected override bool CommitBeforeFailure => true;
    protected override bool FailReloadOnce => true;
    protected override ProjectionDefinition Change(ProjectionDefinition original) => original with { Version = "2.0.0", IsRewindable = !original.IsRewindable };

    async Task Because()
    {
        _failure = await Catch.Exception(() => _grain.SetDefinition(_incoming));
        _definitionAfterFailure = await _grain.GetDefinition();
        await _grain.SetDefinition(_incoming);
    }

    ProjectionDefinition _definitionAfterFailure;

    [Fact] void should_propagate_the_write_failure() => _failure.ShouldBeSame(_writeFailure);
    [Fact] void should_keep_the_original_definition() => _definitionAfterFailure.ShouldEqual(_original);
    [Fact] Task should_notify_subscribers_exactly_once_after_the_retry() => _subscriber.Received(1).OnProjectionDefinitionsChanged(_incoming);
}
