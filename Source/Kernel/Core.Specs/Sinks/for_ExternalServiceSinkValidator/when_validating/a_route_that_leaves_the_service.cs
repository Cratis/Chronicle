// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_route_that_leaves_the_service : given.a_read_model
{
    Exception _result;

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Upsert, "PUT", "https://elsewhere.example/customers/{key}")),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")))));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_say_the_route_must_be_relative() => _result.Message.ShouldContain("relative");
}
