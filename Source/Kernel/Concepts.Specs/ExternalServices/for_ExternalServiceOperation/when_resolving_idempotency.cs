// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices.for_ExternalServiceOperation;

public class when_resolving_idempotency : Specification
{
    static bool Http(string verb, ExternalServiceOperationIdempotency stated = ExternalServiceOperationIdempotency.Unspecified, ExternalServiceOperationRole role = ExternalServiceOperationRole.Upsert) =>
        new ExternalServiceOperation(role, verb, "/x/{key}", Idempotency: stated).IsIdempotent(ExternalServiceEndpointType.Http);

    [Fact] void should_resolve_put_to_idempotent() => Http("PUT").ShouldBeTrue();
    [Fact] void should_resolve_delete_to_idempotent() => Http("DELETE", role: ExternalServiceOperationRole.Remove).ShouldBeTrue();
    [Fact] void should_resolve_get_to_idempotent() => Http("GET").ShouldBeTrue();
    [Fact] void should_resolve_head_to_idempotent() => Http("HEAD").ShouldBeTrue();
    [Fact] void should_resolve_options_to_idempotent() => Http("OPTIONS").ShouldBeTrue();
    [Fact] void should_resolve_a_lower_case_verb_the_same_way() => Http("put").ShouldBeTrue();
    [Fact] void should_resolve_post_to_not_idempotent() => Http("POST").ShouldBeFalse();
    [Fact] void should_resolve_patch_to_not_idempotent() => Http("PATCH").ShouldBeFalse();
    [Fact] void should_let_a_stated_idempotent_override_a_post() => Http("POST", ExternalServiceOperationIdempotency.Idempotent).ShouldBeTrue();
    [Fact] void should_let_a_stated_not_idempotent_override_a_put() => Http("PUT", ExternalServiceOperationIdempotency.NotIdempotent).ShouldBeFalse();
    [Fact] void should_always_treat_a_read_as_idempotent() => Http("POST", role: ExternalServiceOperationRole.Read).ShouldBeTrue();
    [Fact] void should_resolve_an_unstated_grpc_write_to_not_idempotent() =>
        new ExternalServiceOperation(ExternalServiceOperationRole.Upsert, "pkg.Svc/Put", KeyField: "id").IsIdempotent(ExternalServiceEndpointType.Grpc).ShouldBeFalse();
    [Fact] void should_honor_a_stated_idempotent_grpc_write() =>
        new ExternalServiceOperation(ExternalServiceOperationRole.Upsert, "pkg.Svc/Put", KeyField: "id", Idempotency: ExternalServiceOperationIdempotency.Idempotent).IsIdempotent(ExternalServiceEndpointType.Grpc).ShouldBeTrue();
}
