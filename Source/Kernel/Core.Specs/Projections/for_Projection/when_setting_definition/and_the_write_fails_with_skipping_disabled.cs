// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_write_fails_with_skipping_disabled : given.a_projection_grain_whose_definition_write_fails
{
    ProjectionDefinition _reported;

    protected override bool Skipping => false;

    async Task Because()
    {
        await SetIncoming();
        _reported = await _grain.GetDefinition();
    }

    [Fact] void should_rethrow_the_write_failure() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_leave_state_as_it_was_before_this_change() => _reported.ShouldEqual(_incoming);
    [Fact] Task should_not_read_the_stored_definition() => Stored.DidNotReceive().FindOrDefault(Arg.Any<ProjectionId>());
}
