// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_paging_and_response_are_valid : given.a_capture_validator
{
    IEnumerable<CaptureValidationMessage> _url;
    IEnumerable<CaptureValidationMessage> _token;
    IEnumerable<CaptureValidationMessage> _link;

    async Task Because()
    {
        _url = await _validator.Validate(_eventStore, CreateDefinition(source: Source("url paging.next")));
        _token = await _validator.Validate(_eventStore, CreateDefinition(source: Source("token meta.cursor as after")));
        _link = await _validator.Validate(_eventStore, CreateDefinition(source: Source("link")));
    }

    static SourceDefinition Source(string paging) => new(SourceType.Api, Api: ExternalServiceName, Poll: "5m", Response: "items", Paging: paging, Pages: "10");

    [Fact] void should_accept_next_url_paging() => _url.ShouldBeEmpty();
    [Fact] void should_accept_next_token_paging() => _token.ShouldBeEmpty();
    [Fact] void should_accept_link_header_paging() => _link.ShouldBeEmpty();
}
