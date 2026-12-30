// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_CapturePaging;

public class when_parsing : Specification
{
    [Theory]
    [InlineData(null, CapturePagingStyle.None, "", "")]
    [InlineData("  ", CapturePagingStyle.None, "", "")]
    [InlineData("link", CapturePagingStyle.Link, "", "")]
    [InlineData("LINK", CapturePagingStyle.Link, "", "")]
    [InlineData("url paging.next", CapturePagingStyle.Url, "paging.next", "")]
    [InlineData("token meta.cursor as after", CapturePagingStyle.Token, "meta.cursor", "after")]
    [InlineData("token   meta.cursor   AS   after", CapturePagingStyle.Token, "meta.cursor", "after")]
    public void should_parse_a_valid_paging(string? expression, CapturePagingStyle style, string path, string parameter)
    {
        CapturePaging.TryParse(expression, out var paging, out var problem).ShouldBeTrue();
        paging.ShouldEqual(new CapturePaging(style, path, parameter));
        problem.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("sideways")]
    [InlineData("url")]
    [InlineData("url a b")]
    [InlineData("link extra")]
    [InlineData("token meta.cursor")]
    [InlineData("token meta.cursor into after")]
    public void should_refuse_an_invalid_paging_saying_how_to_declare_it(string expression)
    {
        CapturePaging.TryParse(expression, out _, out var problem).ShouldBeFalse();
        problem.ShouldContain("not a valid paging");
    }
}
