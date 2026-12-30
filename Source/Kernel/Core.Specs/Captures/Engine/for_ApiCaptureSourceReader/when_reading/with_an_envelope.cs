// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_an_envelope : given.an_api_capture_source_reader
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _content = new StringContent("""{"total":2,"data":{"items":[{"id":"1"},{"id":"2"}]}}""");
        _source = _source with { Response = "data.items" };
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_read_the_items_at_the_response_path() => _result.Select(_ => _["id"]!.GetValue<string>()).ShouldContainOnly("1", "2");
}
