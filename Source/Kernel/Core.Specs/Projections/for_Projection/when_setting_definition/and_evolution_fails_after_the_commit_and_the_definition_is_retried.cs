// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_evolution_fails_after_the_commit_and_the_definition_is_retried : given.a_projection_with_a_failing_definition_save
{
    Exception _firstFailure;
    Exception _retryFailure;

    protected override bool CommitBeforeFailure => true;
    protected override bool FailEvolutionOnce => true;
    protected override ProjectionDefinition Change(ProjectionDefinition original) => original with { Version = "2.0.0", IsRewindable = !original.IsRewindable };

    async Task Because()
    {
        _firstFailure = await Catch.Exception(() => _grain.SetDefinition(_incoming));
        _retryFailure = await Catch.Exception(() => _grain.SetDefinition(_incoming));
    }

    [Fact] void should_fail_the_first_attempt() => _firstFailure.ShouldNotBeNull();
    [Fact] void should_complete_the_retry() => _retryFailure.ShouldBeNull();
    [Fact] Task should_apply_the_evolution_on_the_retry() => _namespaces.Received(2).GetAll();
}
