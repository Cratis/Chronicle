// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_same_definition_is_retried_after_a_failed_save : given.a_projection_with_a_failing_definition_save
{
    async Task Establish()
    {
        await Catch.Exception(() => _grain.SetDefinition(_incoming));
        _definitions.ClearReceivedCalls();
    }

    async Task Because() => await _grain.SetDefinition(_incoming);

    [Fact] Task should_write_the_retried_definition() => _definitions.Received(1).Save(_incoming);
    [Fact] void should_have_persisted_the_retried_definition() => _persisted.ShouldEqual(_incoming);
}
