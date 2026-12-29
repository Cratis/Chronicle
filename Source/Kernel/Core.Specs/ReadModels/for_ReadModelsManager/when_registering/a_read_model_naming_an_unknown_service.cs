// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class a_read_model_naming_an_unknown_service : given.a_read_model_stored_in_an_external_service
{
    Exception _error;
    IEnumerable<ReadModelDefinition> _definitions;

    protected override IEnumerable<Concepts.ExternalServices.ExternalServiceDefinition> RegisteredServices => [];

    async Task Because()
    {
        _error = await Catch.Exception(() => _manager.RegisterSingle(ReadModel));
        _definitions = await _manager.GetDefinitions();
    }

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<Sinks.ExternalServiceSinkRefused>();
    [Fact] void should_name_the_service() => _error.Message.ShouldContain("CustomersApi");
    [Fact] void should_store_nothing() => _definitions.ShouldBeEmpty();
}
