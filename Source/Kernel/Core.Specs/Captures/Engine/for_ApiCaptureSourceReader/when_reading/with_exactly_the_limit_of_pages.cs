// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_exactly_the_limit_of_pages : given.a_paged_source
{
    int _count;

    void Establish()
    {
        _maximumPages = 2;
        _source = _source with { Paging = "url next", Response = "items" };
        Page("/orders", """{"items":[{"id":"1"}],"next":"/orders?p=2"}""");
        Page("/orders?p=2", """{"items":[{"id":"2"}],"next":null}""");
    }

    async Task Because() => _count = (await _reader.Read(_eventStore, _source)).Count();

    [Fact] void should_succeed_without_failing_on_the_limit() => _count.ShouldEqual(2);
}
