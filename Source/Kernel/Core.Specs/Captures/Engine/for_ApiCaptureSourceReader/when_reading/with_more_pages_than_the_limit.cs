// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_more_pages_than_the_limit : given.a_paged_source
{
    Exception _result;

    void Establish()
    {
        _maximumPages = 3;
        _source = _source with { Paging = "url next" };
        Page("/orders", """{"next":"/orders?p=2"}""");
        Page("/orders?p=2", """{"next":"/orders?p=3"}""");
        Page("/orders?p=3", """{"next":"/orders?p=4"}""");
        Page("/orders?p=4", """{"next":null}""");
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_fail_instead_of_truncating() => _result.ShouldBeOfExactType<CapturePageLimitReached>();
    [Fact] void should_not_read_beyond_the_limit() => _requested.Count.ShouldEqual(3);
}
