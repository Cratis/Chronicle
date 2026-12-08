// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_stored_row_is_missing_and_the_save_fails_before_committing : given.a_projection_with_a_failing_definition_save
{
    Exception _failure;

    async Task Because()
    {
        _rowMissing = true;
        _failure = await Catch.Exception(() => _grain.SetDefinition(_incoming));
    }

    [Fact] void should_propagate_the_write_failure() => _failure.ShouldBeSame(_writeFailure);
    [Fact] Task should_not_notify_subscribers() => _subscriber.DidNotReceive().OnProjectionDefinitionsChanged(Arg.Any<Concepts.Projections.Definitions.ProjectionDefinition>());
    [Fact] Task should_not_enter_evolution() => _namespaces.DidNotReceive().GetAll();
}
