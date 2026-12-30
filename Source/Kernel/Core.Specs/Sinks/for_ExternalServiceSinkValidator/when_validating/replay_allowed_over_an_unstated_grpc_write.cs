// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class replay_allowed_over_an_unstated_grpc_write : given.a_read_model
{
    Exception _result;
    Exception _declared;

    void Establish() => _configuration = new("CustomersApi", "Put", Read: "Get", Replay: ExternalServiceReplay.Allowed);

    static ExternalServiceDefinition Grpc(ExternalServiceOperationIdempotency idempotency) => new(
        "customers-api",
        "CustomersApi",
        new(
            ExternalServiceEndpointType.Grpc,
            new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Writes: new(true, new Dictionary<string, ExternalServiceOperation>
            {
                ["Put"] = new(ExternalServiceOperationRole.Upsert, "customers.Customers/Put", KeyField: "id", Idempotency: idempotency),
                ["Get"] = new(ExternalServiceOperationRole.Read, "customers.Customers/Get", KeyField: "id")
            })));

    void Because()
    {
        _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(ReadModel, Grpc(ExternalServiceOperationIdempotency.Unspecified)));
        _declared = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(ReadModel, Grpc(ExternalServiceOperationIdempotency.Idempotent)));
    }

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_say_a_grpc_write_has_no_default() => _result.Message.ShouldContain("gRPC write is not idempotent");
    [Fact] void should_accept_it_when_stated_idempotent() => _declared.ShouldBeNull();
}
