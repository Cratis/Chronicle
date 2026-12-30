// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class replay_derived_over_a_post_upsert : given.a_read_model
{
    Exception _result;

    void Establish() => _configuration = _configuration with { Replay = ExternalServiceReplay.Derived };

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(
        ReadModel,
        Http(
            true,
            ("Put", new(ExternalServiceOperationRole.Upsert, "POST", "/customers/{key}")),
            ("Delete", new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}")),
            ("Get", new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")))));

    [Fact] void should_accept_it() => _result.ShouldBeNull();
}
