// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_the_read_model_is_changed;

public class and_it_is_announced_without_a_change : given.a_projection_that_has_been_read
{
    async Task Establish()
    {
        _readModel.ClearReceivedCalls();
        _announcedReadModels.Set(_announcedReadModels.Begin(), "store", [await ReadModelWith("id", """{ "type": "integer" }""")]);
    }

    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_not_compile_the_projection_again() => _readModel.DidNotReceive().GetDefinition();
    [Fact] void should_read_as_before() => Properties(_result)["name"].ShouldEqual("Initial");
}
