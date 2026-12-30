// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_http_services_with_typed_verb_builders : Specification
{
    IReadOnlyDictionary<string, Contracts.ExternalServices.ExternalServiceOperation> _operations;

    void Because()
    {
        IExternalServiceBuilder builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://customers.example.com")
            .AllowWrites()
            .HttpPutUpsert("Put", "/customers/{key}")
            .HttpPostUpsert("Post", "/customers/{key}")
            .HttpPatchUpsert("Patch", "/customers/{key}", _ => _.WithMergePatchBody())
            .HttpPostUpsert("PostIdempotent", "/customers/{key}", _ => _.Idempotent())
            .HttpPutUpsert("PutNotIdempotent", "/customers/{key}", _ => _.NotIdempotent())
            .HttpDeleteRemove("Delete", "/customers/{key}")
            .HttpPostRemove("PostRemove", "/customers/{key}/remove")
            .HttpGetRead("Get", "/customers/{key}")
            .HttpPostRead("PostRead", "/customers/{key}/lookup");
        _operations = ((Chronicle.ExternalServices.ExternalServiceBuilder)builder).Build("c", "c").Endpoint.Writes!.Operations.ToDictionary(_ => _.Key, _ => _.Value);
    }

    [Fact] void should_use_put_for_a_put_upsert() => (_operations["Put"].Method, _operations["Put"].Role).ShouldEqual(("PUT", ExternalServiceOperationRole.Upsert));
    [Fact] void should_use_post_for_a_post_upsert() => _operations["Post"].Method.ShouldEqual("POST");
    [Fact] void should_use_patch_for_a_patch_upsert() => _operations["Patch"].Method.ShouldEqual("PATCH");
    [Fact] void should_keep_the_details_of_a_patch_upsert() => _operations["Patch"].Body.ShouldEqual(ExternalServiceOperationBody.MergePatch);
    [Fact] void should_use_delete_for_a_delete_remove() => (_operations["Delete"].Method, _operations["Delete"].Role).ShouldEqual(("DELETE", ExternalServiceOperationRole.Remove));
    [Fact] void should_use_post_for_a_post_remove() => _operations["PostRemove"].Method.ShouldEqual("POST");
    [Fact] void should_use_get_for_a_get_read() => (_operations["Get"].Method, _operations["Get"].Role).ShouldEqual(("GET", ExternalServiceOperationRole.Read));
    [Fact] void should_use_post_for_a_post_read() => _operations["PostRead"].Method.ShouldEqual("POST");
    [Fact] void should_leave_idempotency_to_the_verb_when_not_stated() => _operations["Put"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
    [Fact] void should_state_idempotent_when_asked() => _operations["PostIdempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Idempotent);
    [Fact] void should_state_not_idempotent_when_asked() => _operations["PutNotIdempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.NotIdempotent);
}
