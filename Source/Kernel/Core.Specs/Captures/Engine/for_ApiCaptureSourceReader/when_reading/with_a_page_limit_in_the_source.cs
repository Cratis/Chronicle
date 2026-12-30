// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_a_page_limit_in_the_source : given.a_paged_source
{
    Exception _result;

    void Establish()
    {
        _source = _source with { Paging = "url next", Pages = "2" };
        Page("/orders", """{"next":"/orders?p=2"}""");
        Page("/orders?p=2", """{"next":"/orders?p=3"}""");
        Page("/orders?p=3", """{"next":null}""");
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_use_the_lower_limit_of_the_source() => _result.ShouldBeOfExactType<CapturePageLimitReached>();
    [Fact] void should_not_read_beyond_it() => _requested.Count.ShouldEqual(2);
}
