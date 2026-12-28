// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class a_read_model_naming_a_service_that_does_not_allow_writes : given.a_read_model_stored_in_an_external_service
{
    Exception _error;
    IEnumerable<ReadModelDefinition> _definitions;

    protected override IEnumerable<Concepts.ExternalServices.ExternalServiceDefinition> RegisteredServices => [Customers(allowWrites: false)];

    async Task Because()
    {
        _error = await Catch.Exception(() => _manager.RegisterSingle(ReadModel));
        _definitions = await _manager.GetDefinitions();
    }

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<Sinks.ExternalServiceSinkRefused>();
    [Fact] void should_say_why() => _error.Message.ShouldContain("does not allow writes");
    [Fact] void should_store_nothing() => _definitions.ShouldBeEmpty();
}
