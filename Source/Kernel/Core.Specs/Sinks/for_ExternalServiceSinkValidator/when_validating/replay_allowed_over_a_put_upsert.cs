// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class replay_allowed_over_a_put_upsert : given.a_read_model
{
    Exception _result;

    void Establish() => _configuration = _configuration with { Replay = ExternalServiceReplay.Allowed };

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(ReadModel, CompleteHttp()));

    [Fact] void should_accept_it_because_a_put_is_idempotent_by_its_verb() => _result.ShouldBeNull();
}
