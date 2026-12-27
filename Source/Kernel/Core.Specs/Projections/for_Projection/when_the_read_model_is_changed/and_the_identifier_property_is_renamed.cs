// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_the_read_model_is_changed;

public class and_the_identifier_property_is_renamed : given.a_projection_that_has_been_read
{
    async Task Establish() => Register(await ReadModelWith("Id", """{ "type": "integer" }"""));
    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_set_the_renamed_property() => Properties(_result).ContainsKey("Id").ShouldBeTrue();
    [Fact] void should_not_set_the_former_property() => Properties(_result).ContainsKey("id").ShouldBeFalse();
}
