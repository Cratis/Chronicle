// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_write_fails_after_commit_with_skipping_enabled : given.a_projection_grain_whose_definition_write_fails
{
    ProjectionDefinition _reported;

    void Establish() => Stored.FindOrDefault(_stored.Identifier).Returns(_incoming);

    async Task Because()
    {
        await SetIncoming();
        _reported = await _grain.GetDefinition();
    }

    [Fact] void should_rethrow_the_write_failure() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_reconcile_state_to_the_committed_definition() => _reported.ShouldEqual(_incoming);
    [Fact] Task should_tell_subscribers_about_the_committed_definition() => _subscriber.Received(1).OnProjectionDefinitionsChanged(_incoming);
}
