// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_a_changed_definition_is_retried_after_it_committed_with_a_failure : given.a_projection_with_a_failing_definition_save
{
    protected override bool CommitBeforeFailure => true;
    protected override ProjectionDefinition Change(ProjectionDefinition original) => original with { Version = "2.0.0", IsRewindable = !original.IsRewindable };

    async Task Because()
    {
        await _grain.SetDefinition(_incoming);
        await _grain.SetDefinition(_incoming);
    }

    [Fact] Task should_notify_subscribers_exactly_once() => _subscriber.Received(1).OnProjectionDefinitionsChanged(Arg.Any<ProjectionDefinition>());
    [Fact] Task should_evolve_exactly_once() => _namespaces.Received(1).GetAll();
}
