// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_latest_generation_has_no_Id_property : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns(ReadModelWithGenerations(
            _stored.ReadModel,
            (ReadModelGeneration.First, ["Id"]),
            (2u, ["id"])));
    }

    async Task Because() => await _grain.SetDefinition(_stored);

    [Fact] void should_use_the_identifier_property_of_the_latest_generation() => IdentifierPropertyName.ShouldEqual("id");
}
