// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Concepts.Sinks.for_ExternalServiceSinkConfiguration;

public class when_deriving_replay : Specification
{
    static ExternalServiceDefinition Service(string upsertVerb, string removeVerb = "DELETE", ExternalServiceOperationIdempotency upsertStated = ExternalServiceOperationIdempotency.Unspecified) => new(
        "customers-api",
        "CustomersApi",
        new(
            ExternalServiceEndpointType.Http,
            new("https://customers.example", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Writes: new(true, new Dictionary<string, ExternalServiceOperation>
            {
                ["Upsert"] = new(ExternalServiceOperationRole.Upsert, upsertVerb, "/customers/{key}", Idempotency: upsertStated),
                ["Remove"] = new(ExternalServiceOperationRole.Remove, removeVerb, "/customers/{key}"),
                ["Read"] = new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")
            })));

    static ExternalServiceSinkConfiguration Sink(ExternalServiceReplay replay) => new("CustomersApi", "Upsert", "Remove", "Read", replay);

    [Fact] void should_derive_by_default() => new ExternalServiceSinkConfiguration("CustomersApi", "Upsert").Replay.ShouldEqual(ExternalServiceReplay.Derived);
    [Fact] void should_allow_replay_when_every_write_is_idempotent_by_verb() => Sink(ExternalServiceReplay.Derived).IsReplayableAgainst([Service("PUT")]).ShouldBeTrue();
    [Fact] void should_not_allow_replay_when_a_post_upsert_is_not_stated() => Sink(ExternalServiceReplay.Derived).IsReplayableAgainst([Service("POST")]).ShouldBeFalse();
    [Fact] void should_allow_replay_when_a_post_upsert_is_stated_idempotent() =>
        Sink(ExternalServiceReplay.Derived).IsReplayableAgainst([Service("POST", upsertStated: ExternalServiceOperationIdempotency.Idempotent)]).ShouldBeTrue();
    [Fact] void should_not_allow_replay_when_the_remove_is_a_post() => Sink(ExternalServiceReplay.Derived).IsReplayableAgainst([Service("PUT", "POST")]).ShouldBeFalse();
    [Fact] void should_never_widen_what_the_operations_allow_when_none() => Sink(ExternalServiceReplay.None).IsReplayableAgainst([Service("PUT")]).ShouldBeFalse();
    [Fact] void should_not_treat_an_unresolved_derived_as_replayable() => Sink(ExternalServiceReplay.Derived).IsReplayable.ShouldBeFalse();
    [Fact] void should_name_the_operations_that_are_not_idempotent() => Sink(ExternalServiceReplay.Derived).NonIdempotentWrites([Service("POST", "POST")]).Select(_ => _.Operation).ShouldContainOnly("Upsert", "Remove");

    [Fact] void should_consider_every_service_the_sink_writes_to() =>
        new ExternalServiceSinkConfiguration("CustomersApi", "Upsert", "Remove", "Read", ExternalServiceReplay.Derived, [new("CustomersApi", "Upsert")])
            .IsReplayableAgainst([Service("POST")]).ShouldBeFalse();
}
