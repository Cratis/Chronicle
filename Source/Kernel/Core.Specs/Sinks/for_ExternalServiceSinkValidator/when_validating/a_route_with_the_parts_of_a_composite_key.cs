// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_route_with_the_parts_of_a_composite_key : given.a_read_model
{
    Exception _result;

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Upsert, "PUT", "/groups/{group}/members/{member}")),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/groups/{group}/members/{member}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/groups/{group}/members/{member}")))));

    [Fact] void should_accept_it() => _result.ShouldBeNull();
}
