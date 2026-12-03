// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_read_model_lookup_fails_after_an_Id_was_resolved : given.a_projection_grain_resolving_its_identifier_property
{
    Exception _exception;

    async Task Establish()
    {
        ReadModels.FindOrDefault(_stored.ReadModel).Returns(ReadModelWith(_stored.ReadModel, "Id"));
        await _grain.SetDefinition(_stored);
        ReadModels.FindOrDefault(_stored.ReadModel).Returns<ReadModelDefinition?>(_ => throw new TimeoutException());
    }

    async Task Because() => _exception = await Catch.Exception(() => _grain.SetDefinition(_stored));

    [Fact] void should_propagate_the_failure() => _exception.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_keep_the_previous_identifier_property() => IdentifierPropertyName.ShouldEqual("Id");
}
