// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_paging_by_a_numeric_token : given.a_paged_source
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _source = _source with { Paging = "token nextOffset as offset" };
        Page("/orders", """{"nextOffset":50,"x":1}""");
        Page("/orders?offset=50", """{"nextOffset":null}""");
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_send_the_number_as_text() => _requested.Select(_ => _.PathAndQuery).ShouldEqual(["/orders", "/orders?offset=50"]);
    [Fact] void should_read_the_object_responses_as_items() => _result.Count().ShouldEqual(2);
}
