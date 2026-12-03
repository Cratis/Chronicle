// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_read_model_read_fails_while_the_read_model_exists : given.a_projection_grain_resolving_its_identifier_property
{
    Exception _exception;

    void Establish()
    {
        ReadModels.Has(_stored.ReadModel).Returns(true);
        ReadModels.Get(_stored.ReadModel).Returns<ReadModelDefinition>(_ => throw new TimeoutException());
    }

    async Task Because() => _exception = await Catch.Exception(() => _grain.SetDefinition(_stored));

    [Fact] void should_not_swallow_the_failure() => _exception.ShouldBeOfExactType<TimeoutException>();
}
