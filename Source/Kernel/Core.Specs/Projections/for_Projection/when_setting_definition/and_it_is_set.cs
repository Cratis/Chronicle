// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_it_is_set : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns(ReadModelWith(_stored.ReadModel, "id"));
    }

    async Task Because() => await _grain.SetDefinition(_stored);

    [Fact] void should_use_id_as_identifier_property() => IdentifierPropertyName.ShouldEqual("id");
    [Fact] void should_read_only_its_own_read_model_definition() => ReadModels.Received(1).Get(_stored.ReadModel);
    [Fact] void should_not_load_all_read_model_definitions_for_the_identifier() => ReadModels.DidNotReceive().GetAll();
}
