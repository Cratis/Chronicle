// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_reconcile_read_fails_with_skipping_enabled : given.a_projection_grain_whose_definition_write_fails
{
    ProjectionDefinition _reported;

    void Establish() => Stored.FindOrDefault(_stored.Identifier).Returns<ProjectionDefinition?>(_ => throw new InvalidOperationException("read failed"));

    async Task Because()
    {
        await SetIncoming();
        _reported = await _grain.GetDefinition();
    }

    [Fact] void should_rethrow_the_write_failure() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_keep_the_previous_definition_in_state() => _reported.ShouldEqual(_stored);
    [Fact] Task should_not_notify_subscribers() => _subscriber.DidNotReceive().OnProjectionDefinitionsChanged(Arg.Any<ProjectionDefinition>());
}
