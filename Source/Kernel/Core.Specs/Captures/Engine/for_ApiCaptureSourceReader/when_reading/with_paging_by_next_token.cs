// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_paging_by_next_token : given.a_paged_source
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _source = _source with { Route = "orders?status=open", Response = "data", Paging = "token meta.cursor as after" };
        Page("/orders?status=open", """{"data":[{"id":"1"}],"meta":{"cursor":"abc 1"}}""");
        Page("/orders?status=open&after=abc+1", """{"data":[{"id":"2"}],"meta":{"cursor":"def"}}""");
        Page("/orders?status=open&after=def", """{"data":[{"id":"3"}],"meta":{"cursor":""}}""");
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_read_every_page() => _result.Select(_ => _["id"]!.GetValue<string>()).ShouldContainOnly("1", "2", "3");
    [Fact] void should_send_the_token_as_the_named_query_parameter_keeping_the_query() => _requested.Select(_ => _.Query).ShouldEqual(["?status=open", "?status=open&after=abc+1", "?status=open&after=def"]);
}
