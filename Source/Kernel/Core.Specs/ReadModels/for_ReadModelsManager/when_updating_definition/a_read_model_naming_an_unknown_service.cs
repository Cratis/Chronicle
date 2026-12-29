// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_updating_definition;

public class a_read_model_naming_an_unknown_service : given.a_read_model_stored_in_an_external_service
{
    Exception _error;

    protected override IEnumerable<Concepts.ExternalServices.ExternalServiceDefinition> RegisteredServices => [];

    async Task Because() => _error = await Catch.Exception(() => _manager.UpdateDefinition(ReadModel));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<Sinks.ExternalServiceSinkRefused>();
}
