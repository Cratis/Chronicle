// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_paging_by_link_header : given.a_paged_source
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _source = _source with { Paging = "link" };
        Page("/orders", """[{"id":"1"}]""", "<https://orders.example/orders?page=1>; rel=\"prev\", <orders?page=2>; rel=\"next\"");
        Page("/orders?page=2", """[{"id":"2"}]""", "<https://orders.example/orders?page=3>; rel=\"last next\"");
        Page("/orders?page=3", """[{"id":"3"}]""", "<https://orders.example/orders?page=2>; rel=\"prev\"");
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_read_every_page() => _result.Select(_ => _["id"]!.GetValue<string>()).ShouldContainOnly("1", "2", "3");
    [Fact] void should_stop_when_there_is_no_next_link() => _requested.Count.ShouldEqual(3);
}
