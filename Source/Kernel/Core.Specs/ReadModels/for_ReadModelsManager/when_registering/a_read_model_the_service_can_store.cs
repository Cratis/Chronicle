// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class a_read_model_the_service_can_store : given.a_read_model_stored_in_an_external_service
{
    Exception _error;
    IEnumerable<ReadModelDefinition> _definitions;

    async Task Because()
    {
        _error = await Catch.Exception(() => _manager.RegisterSingle(ReadModel));
        _definitions = await _manager.GetDefinitions();
    }

    [Fact] void should_register_it() => _error.ShouldBeNull();
    [Fact] void should_keep_the_definition() => _definitions.Single().Sink.ExternalService.Service.Value.ShouldEqual("CustomersApi");
}
