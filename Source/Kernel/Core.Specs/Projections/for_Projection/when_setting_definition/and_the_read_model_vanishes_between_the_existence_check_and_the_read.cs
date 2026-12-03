// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_read_model_vanishes_between_the_existence_check_and_the_read : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true, false);
        ReadModels.Get(_stored.ReadModel).Returns<ReadModelDefinition>(_ => throw new InvalidOperationException());
    }

    async Task Because() => await _grain.SetDefinition(_stored);

    [Fact] void should_use_the_default_id_identifier_property() => IdentifierPropertyName.ShouldEqual("id");
}
