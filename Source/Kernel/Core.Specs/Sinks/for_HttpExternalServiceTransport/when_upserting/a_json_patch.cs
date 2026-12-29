// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_json_patch : given.a_members_service
{
    async Task Because() => await _transport.Upsert(
        "PatchMember",
        _key,
        new JsonObject { ["Id"] = "owned-by-the-service", ["DisplayName"] = "Ada Lovelace", ["Role"] = "admin" },
        _call,
        CancellationToken.None,
        new JsonObject { ["Id"] = "m-1", ["DisplayName"] = "Ada", ["Role"] = "admin", ["CreatedBy"] = "someone" });

    [Fact] void should_use_the_method_of_the_operation() => _request.Method.ShouldEqual(HttpMethod.Patch);
    [Fact] void should_send_a_json_patch_content_type() => _request.Content!.Headers.ContentType!.MediaType.ShouldEqual("application/json-patch+json");
    [Fact] void should_only_patch_what_differs() => JsonNode.Parse(_body)!.AsArray().Count.ShouldEqual(1);
    [Fact] void should_replace_the_changed_property() => JsonNode.Parse(_body)![0]!["op"]!.GetValue<string>().ShouldEqual("replace");
    [Fact] void should_use_the_name_the_service_expects() => JsonNode.Parse(_body)![0]!["path"]!.GetValue<string>().ShouldEqual("/display_name");
    [Fact] void should_carry_the_new_value() => JsonNode.Parse(_body)![0]!["value"]!.GetValue<string>().ShouldEqual("Ada Lovelace");
}
