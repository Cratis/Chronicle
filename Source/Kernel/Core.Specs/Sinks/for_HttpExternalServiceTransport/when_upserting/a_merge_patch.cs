// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_merge_patch : given.a_members_service
{
    async Task Because() => await _transport.Upsert(
        "MergeMember",
        _key,
        new JsonObject { ["DisplayName"] = "Ada Lovelace", ["Role"] = "admin" },
        _call,
        CancellationToken.None,
        new JsonObject { ["DisplayName"] = "Ada", ["Role"] = "admin" });

    [Fact] void should_send_a_merge_patch_content_type() => _request.Content!.Headers.ContentType!.MediaType.ShouldEqual("application/merge-patch+json");
    [Fact] void should_send_only_what_differs() => _body.ShouldEqual("{\"display_name\":\"Ada Lovelace\"}");
}
