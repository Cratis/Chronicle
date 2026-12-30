// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_an_envelope_path_that_is_not_there : given.an_api_capture_source_reader
{
    Exception _result;

    void Establish()
    {
        _content = new StringContent("""{"data":"not an object"}""");
        _source = _source with { Response = "data.items" };
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_fail_clearly() => _result.ShouldBeOfExactType<CaptureResponseUnusable>();
}
