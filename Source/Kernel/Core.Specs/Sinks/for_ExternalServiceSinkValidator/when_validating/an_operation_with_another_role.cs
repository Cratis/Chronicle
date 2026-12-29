// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class an_operation_with_another_role : given.a_read_model
{
    Exception _result;

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")))));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_name_the_operation() => _result.Message.ShouldContain("'Put'");
}
