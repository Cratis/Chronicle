// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_grpc_method_that_is_not_a_method : given.a_read_model
{
    Exception _result;

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        new ExternalServiceDefinition(
            "customers-api",
            "CustomersApi",
            new(
                ExternalServiceEndpointType.Grpc,
                new("http://customers:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = new(ExternalServiceOperationRole.Upsert, "customers.Customers"),
                        ["Delete"] = new(ExternalServiceOperationRole.Remove, "customers.Customers/Delete"),
                        ["Get"] = new(ExternalServiceOperationRole.Read, "customers.Customers/Get")
                    })))));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
}
