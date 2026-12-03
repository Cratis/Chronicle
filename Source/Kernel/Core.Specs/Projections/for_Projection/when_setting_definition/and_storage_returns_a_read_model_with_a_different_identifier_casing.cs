// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_storage_returns_a_read_model_with_a_different_identifier_casing : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns(ReadModelWith(_stored.ReadModel.Value.ToUpperInvariant(), "Id"));
    }

    async Task Because() => await _grain.SetDefinition(_stored);

    [Fact] void should_treat_it_as_a_miss_and_use_the_default_id_identifier_property() => IdentifierPropertyName.ShouldEqual("id");
}
