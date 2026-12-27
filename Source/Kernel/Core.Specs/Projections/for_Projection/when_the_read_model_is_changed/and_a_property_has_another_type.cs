// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_the_read_model_is_changed;

public class and_a_property_has_another_type : given.a_projection_that_has_been_read
{
    async Task Establish() => Register(await ReadModelWith("id", """{ "type": "number", "format": "decimal" }"""));
    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_read_the_property_with_its_new_type() => Properties(_result)["value"].ShouldEqual(42m);
}
