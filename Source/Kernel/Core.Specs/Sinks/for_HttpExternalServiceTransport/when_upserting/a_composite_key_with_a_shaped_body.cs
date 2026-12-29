// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_composite_key_with_a_shaped_body : given.a_members_service
{
    async Task Because() => await _transport.Upsert("PutMember", _key, new JsonObject { ["Id"] = "owned-by-the-service", ["DisplayName"] = "Ada", ["Role"] = "admin" }, _call, CancellationToken.None);

    [Fact] void should_put_each_part_of_the_key_in_the_route() => _request.RequestUri.AbsoluteUri.ShouldEqual("https://members.example/groups/staff/members/ada");
    [Fact] void should_rename_the_property() => JsonNode.Parse(_body)!["display_name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_not_send_the_original_name() => JsonNode.Parse(_body)!.AsObject().ContainsKey("DisplayName").ShouldBeFalse();
    [Fact] void should_not_send_an_omitted_property() => JsonNode.Parse(_body)!.AsObject().ContainsKey("Id").ShouldBeFalse();
    [Fact] void should_keep_the_other_properties() => JsonNode.Parse(_body)!["Role"]!.GetValue<string>().ShouldEqual("admin");
    [Fact] void should_add_the_static_value() => JsonNode.Parse(_body)!["source"]!.GetValue<string>().ShouldEqual("chronicle");
}
