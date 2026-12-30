// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_a_next_page_that_loops : given.a_paged_source
{
    Exception _result;

    void Establish()
    {
        _source = _source with { Paging = "url next" };
        Page("/orders", """{"next":"/orders?p=2"}""");
        Page("/orders?p=2", """{"next":"/orders"}""");
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_fail_instead_of_looping() => _result.ShouldBeOfExactType<CaptureResponseUnusable>();
}
