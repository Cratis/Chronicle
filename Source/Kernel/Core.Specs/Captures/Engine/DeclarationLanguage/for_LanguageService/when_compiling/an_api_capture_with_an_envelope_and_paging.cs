// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.Engine.DeclarationLanguage.for_LanguageService.when_compiling;

public class an_api_capture_with_an_envelope_and_paging : for_LanguageService.given.a_language_service
{
    const string Declaration = """
        capture Customers
          source api
            api CustomersApi
            route /customers
            poll 5m
            response data.items
            paging token meta.cursor as after
            pages 20
          key customerId
          append CustomerChanged
            when email
            email = $.email
        """;

    CaptureDefinition _result;

    void Because() => _result = Compile(Declaration);

    [Fact] void should_have_the_response_path() => _result.Source.Response.ShouldEqual("data.items");
    [Fact] void should_have_the_paging() => _result.Source.Paging.ShouldEqual("token meta.cursor as after");
    [Fact] void should_have_the_page_limit() => _result.Source.Pages.ShouldEqual("20");
    [Fact] void should_keep_the_route() => _result.Source.Route.ShouldEqual("/customers");
}
