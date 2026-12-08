// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_a_changed_definition_commits_before_the_save_reports_failure : given.a_projection_with_a_failing_definition_save
{
    Exception _failure;

    protected override bool CommitBeforeFailure => true;
    protected override ProjectionDefinition Change(ProjectionDefinition original) => original with { Version = "2.0.0", IsRewindable = !original.IsRewindable };

    async Task Because() => _failure = await Catch.Exception(() => _grain.SetDefinition(_incoming));

    [Fact] void should_not_fail() => _failure.ShouldBeNull();
    [Fact] Task should_notify_subscribers_once_with_the_incoming_definition() => _subscriber.Received(1).OnProjectionDefinitionsChanged(_incoming);
    [Fact] Task should_enter_evolution() => _namespaces.Received(1).GetAll();
    [Fact] async Task should_serve_the_incoming_definition() => (await _grain.GetDefinition()).ShouldEqual(_incoming);
}
