// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_it_is_set_twice : given.a_projection_grain_resolving_its_identifier_property
{
    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns(ReadModelWith(_stored.ReadModel, "id"));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_stored);
        await _grain.SetDefinition(_stored);
    }

    [Fact] void should_look_up_the_read_model_on_every_call() => ReadModels.Received(2).Get(_stored.ReadModel);
}
