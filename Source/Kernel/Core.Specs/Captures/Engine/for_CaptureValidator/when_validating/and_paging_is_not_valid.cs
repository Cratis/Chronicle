// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_paging_is_not_valid : given.a_capture_validator
{
    IEnumerable<CaptureValidationMessage> _unknownStyle;
    IEnumerable<CaptureValidationMessage> _tokenWithoutParameter;
    IEnumerable<CaptureValidationMessage> _badLimit;
    IEnumerable<CaptureValidationMessage> _limitWithoutPaging;

    async Task Because()
    {
        _unknownStyle = await Validate(paging: "sideways");
        _tokenWithoutParameter = await Validate(paging: "token meta.cursor");
        _badLimit = await Validate(paging: "link", pages: "zero");
        _limitWithoutPaging = await Validate(pages: "5");
    }

    Task<IEnumerable<CaptureValidationMessage>> Validate(string? paging = null, string? pages = null) =>
        _validator.Validate(_eventStore, CreateDefinition(source: new SourceDefinition(SourceType.Api, Api: ExternalServiceName, Poll: "5m", Paging: paging, Pages: pages)));

    [Fact] void should_refuse_an_unknown_style() => _unknownStyle.Single().Message.ShouldContain("not a valid paging");
    [Fact] void should_refuse_a_token_without_its_parameter() => _tokenWithoutParameter.Single().Message.ShouldContain("not a valid paging");
    [Fact] void should_refuse_a_page_limit_that_is_not_a_positive_number() => _badLimit.Single().Message.ShouldContain("not a valid page limit");
    [Fact] void should_refuse_a_page_limit_without_paging() => _limitWithoutPaging.Single().Message.ShouldContain("needs paging");
}
