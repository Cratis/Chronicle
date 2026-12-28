// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_the_read_model_is_changed;

public class and_an_old_announcement_arrives : given.a_projection_that_has_been_read
{
    async Task Establish()
    {
        Register(await ReadModelWith("Id", """{ "type": "integer" }"""));
        await Fold(Event(_created, 0));
        _announcedReadModels.Set(_announcedReadModels.Begin(), "store", [_model]);
    }

    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_set_the_identifier_from_the_compiled_definition() => Properties(_result)["Id"].ShouldEqual("key");
    [Fact] void should_not_set_the_identifier_from_the_old_definition() => Properties(_result).ContainsKey("id").ShouldBeFalse();
}
