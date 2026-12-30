// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_an_envelope_holding_one_instance : given.an_api_capture_source_reader
{
    IEnumerable<JsonObject> _result;

    void Establish()
    {
        _content = new StringContent("""{"result":{"id":"7"}}""");
        _source = _source with { Response = "result" };
    }

    async Task Because() => _result = await _reader.Read(_eventStore, _source);

    [Fact] void should_read_the_instance_as_one_item() => _result.Single()["id"]!.GetValue<string>().ShouldEqual("7");
}
