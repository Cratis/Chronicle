// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class with_a_next_url_on_another_origin : given.a_paged_source
{
    Exception _result;

    void Establish()
    {
        _source = _source with { Paging = "url next" };
        Page("/orders", """{"next":"https://elsewhere.example/orders?p=2"}""");
    }

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, _source));

    [Fact] void should_refuse_to_leave_the_external_service() => _result.ShouldBeOfExactType<CaptureRouteOutsideExternalService>();
    [Fact] void should_not_send_a_request_to_the_other_origin() => _requested.ShouldEachConformTo(_ => _.Host == "orders.example");
}
