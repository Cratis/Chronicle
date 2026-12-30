// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class replay_allowed_over_a_put_upsert_declared_not_idempotent : given.a_read_model
{
    Exception _result;

    void Establish() => _configuration = _configuration with { Replay = ExternalServiceReplay.Allowed };

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}", Idempotency: ExternalServiceOperationIdempotency.NotIdempotent)),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")))));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_say_it_is_declared_not_idempotent() => _result.Message.ShouldContain("declared not idempotent");
}
