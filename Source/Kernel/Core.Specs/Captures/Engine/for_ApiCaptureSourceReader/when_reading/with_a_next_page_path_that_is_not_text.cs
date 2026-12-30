// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_a_next_page_path_that_is_not_text : given.a_paged_source
{
    Exception _result;

    void Establish()
    {
        _source = _source with { Paging = "url next" };
        Page("/orders", """{"next":{"href":"/orders?p=2"}}""");
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_fail_clearly() => _result.ShouldBeOfExactType<CaptureResponseUnusable>();
}
