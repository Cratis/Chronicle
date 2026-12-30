// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_a_paging_that_is_not_valid : given.a_paged_source
{
    Exception _result;

    void Establish() => _source = _source with { Paging = "sideways" };

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_fail_clearly() => _result.ShouldBeOfExactType<CaptureResponseUnusable>();
    [Fact] void should_not_send_a_request() => _requested.ShouldBeEmpty();
}
