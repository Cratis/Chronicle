// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_paging_by_next_url : given.a_paged_source
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        Page("/orders", """{"items":[{"id":"1"}],"paging":{"next":"/orders?page=2"}}""");
        Page("/orders?page=2", """{"items":[{"id":"2"}],"paging":{"next":"https://orders.example/orders?page=3"}}""");
        Page("/orders?page=3", """{"items":[{"id":"3"}],"paging":{"next":null}}""");
        _source = _source with { Response = "items", Paging = "url paging.next" };
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_read_every_page() => _result.Select(_ => _["id"]!.GetValue<string>()).ShouldContainOnly("1", "2", "3");
    [Fact] void should_request_each_page_once_in_order() => _requested.Select(_ => _.PathAndQuery).ShouldEqual(["/orders", "/orders?page=2", "/orders?page=3"]);
}
