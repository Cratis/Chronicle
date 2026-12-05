// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_save_reports_failure_after_committing : given.a_projection_with_a_failing_definition_save
{
    Exception _failure;

    protected override bool CommitBeforeFailure => true;

    async Task Because() => _failure = await Catch.Exception(() => _grain.SetDefinition(_incoming));

    [Fact] void should_propagate_the_write_failure() => _failure.ShouldBeSame(_writeFailure);
    [Fact] async Task should_serve_the_definition_that_actually_committed() => (await _grain.GetDefinition()).ShouldEqual(_incoming);
}
