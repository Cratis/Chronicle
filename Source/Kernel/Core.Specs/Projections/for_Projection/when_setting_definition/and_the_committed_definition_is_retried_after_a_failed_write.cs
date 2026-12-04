// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_committed_definition_is_retried_after_a_failed_write : given.a_projection_grain_whose_definition_write_fails
{
    ProjectionDefinition _reported;

    void Establish() => Stored.FindOrDefault(_stored.Identifier).Returns(_incoming);

    async Task Because()
    {
        await SetIncoming();
        _stateStorage.WriteStateAsync().Returns(Task.CompletedTask);
        await _grain.SetDefinition(_incoming);
        _reported = await _grain.GetDefinition();
    }

    [Fact] void should_report_the_committed_definition() => _reported.ShouldEqual(_incoming);
    [Fact] Task should_have_told_subscribers_once_about_the_change() => _subscriber.Received(1).OnProjectionDefinitionsChanged(_incoming);
}
