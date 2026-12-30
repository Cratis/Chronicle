// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class replay_allowed_over_an_upsert_declared_idempotent : given.a_read_model
{
    Exception _result;

    void Establish() => _configuration = _configuration with { Replay = ExternalServiceReplay.Allowed };

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Upsert, "POST", "/customers/{key}", Idempotency: ExternalServiceOperationIdempotency.Idempotent)),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")))));

    [Fact] void should_accept_it() => _result.ShouldBeNull();
}
