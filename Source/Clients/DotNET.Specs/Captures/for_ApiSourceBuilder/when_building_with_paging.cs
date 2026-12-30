// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Specs.Captures.for_ApiSourceBuilder;

public class when_building_with_paging : Specification
{
    SourceDefinition _url;
    SourceDefinition _token;
    SourceDefinition _link;
    SourceDefinition _plain;

    void Because()
    {
        var url = new Chronicle.Captures.ApiSourceBuilder("Orders");
        url.PollEvery("5m").OnRoute("/orders").SelectFromResponse("data.items").PagedByNextUrl("paging.next").MaxPages(20);
        _url = url.Build();

        var token = new Chronicle.Captures.ApiSourceBuilder("Orders");
        token.PagedByNextToken("meta.cursor", "after");
        _token = token.Build();

        var link = new Chronicle.Captures.ApiSourceBuilder("Orders");
        link.PagedByLinkHeader();
        _link = link.Build();

        _plain = new Chronicle.Captures.ApiSourceBuilder("Orders").Build();
    }

    [Fact] void should_declare_the_response_path() => _url.Response.ShouldEqual("data.items");
    [Fact] void should_declare_the_next_url_paging() => _url.Paging.ShouldEqual("url paging.next");
    [Fact] void should_declare_the_page_limit() => _url.Pages.ShouldEqual("20");
    [Fact] void should_keep_the_route_and_poll() => (_url.Route, _url.Poll).ShouldEqual(("/orders", "5m"));
    [Fact] void should_declare_the_next_token_paging_with_its_parameter() => _token.Paging.ShouldEqual("token meta.cursor as after");
    [Fact] void should_declare_the_link_header_paging() => _link.Paging.ShouldEqual("link");
    [Fact] void should_declare_nothing_by_default() => (_plain.Response, _plain.Paging, _plain.Pages).ShouldEqual((null, null, null));
}
