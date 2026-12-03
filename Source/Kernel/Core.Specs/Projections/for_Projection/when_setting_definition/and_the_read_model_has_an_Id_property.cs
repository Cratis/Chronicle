// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_read_model_has_an_Id_property : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        var readModel = ReadModelWith(_stored.ReadModel, "Id");
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns(readModel);
    }

    async Task Because() => await _grain.SetDefinition(_stored);

    [Fact] void should_use_Id_as_identifier_property() => IdentifierPropertyName.ShouldEqual("Id");
}
