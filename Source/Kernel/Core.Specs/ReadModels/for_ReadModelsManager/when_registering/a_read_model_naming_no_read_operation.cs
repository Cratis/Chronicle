// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class a_read_model_naming_no_read_operation : given.a_read_model_stored_in_an_external_service
{
    Exception _error;

    protected override Concepts.Sinks.ExternalServiceSinkConfiguration Target => new("CustomersApi", "Put", "Delete");

    async Task Because() => _error = await Catch.Exception(() => _manager.RegisterSingle(ReadModel));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<Sinks.ExternalServiceSinkRefused>();
    [Fact] void should_say_a_read_operation_is_needed() => _error.Message.ShouldContain("read operation");
}
