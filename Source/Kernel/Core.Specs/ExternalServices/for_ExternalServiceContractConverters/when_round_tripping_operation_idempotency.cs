// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_round_tripping_operation_idempotency : Specification
{
    ExternalServiceDefinition _result;
    Contracts.ExternalServices.ExternalServiceDefinition _wire;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://customers", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var writes = new ExternalServiceWrites(true, new Dictionary<string, ExternalServiceOperation>
        {
            ["Idempotent"] = new(ExternalServiceOperationRole.Upsert, "POST", "/a/{key}", Idempotency: ExternalServiceOperationIdempotency.Idempotent),
            ["NotIdempotent"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/b/{key}", Idempotency: ExternalServiceOperationIdempotency.NotIdempotent),
            ["Unstated"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/c/{key}")
        });
        var definition = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http, Writes: writes));
        _wire = definition.ToContract();
        _result = _wire.ToKernel();
    }

    [Fact] void should_preserve_idempotent() => _result.Endpoint.Writes!.Operations["Idempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Idempotent);
    [Fact] void should_preserve_not_idempotent() => _result.Endpoint.Writes!.Operations["NotIdempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.NotIdempotent);
    [Fact] void should_keep_an_unstated_operation_unspecified() => _result.Endpoint.Writes!.Operations["Unstated"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
    [Fact] void should_carry_the_value_on_the_wire() => _wire.Endpoint.Writes!.Operations["Idempotent"].Idempotency.ShouldEqual(Contracts.ExternalServices.ExternalServiceOperationIdempotency.Idempotent);
}
