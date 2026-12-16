// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Patterns.for_FacetSet.when_creating;

/// <summary>
/// Holds the constructor to the canonicalization it has always had - filter unspecified, first one per name wins,
/// ordered by name - so a fast path for already canonical input can never change a facet or a key. Cases are
/// "name=value" pairs separated by commas; an empty value is unspecified.
/// </summary>
public class equivalent_to_the_reference_canonicalization : Specification
{
    [Theory]
    [InlineData("")]
    [InlineData("b=1")]
    [InlineData("a=1,b=2,c=3")]
    [InlineData("c=3,a=1,b=2")]
    [InlineData("a=1,a=2,b=3")]
    [InlineData("b=1,a=2,a=3")]
    [InlineData("a=1,a=1")]
    [InlineData("a=,b=2")]
    [InlineData("a=1,b=,c=3")]
    [InlineData("a=")]
    [InlineData("B=1,a=2")]
    [InlineData("a=1,aa=2,b=3")]
    [InlineData("a=1,b=2,b=3,c=4")]
    public void should_produce_the_same_facets_and_key_as_the_reference(string description)
    {
        var input = Parse(description);
        var expected = Reference(input);

        var result = new FacetSet(input);

        result.Facets.ToArray().ShouldEqual(expected);
        result.Key.Value.ShouldEqual(ReferenceKey(expected));
    }

    [Fact]
    void should_not_be_affected_by_later_changes_to_the_input()
    {
        var buffer = new[] { new Facet(new FacetName("a"), "1"), new Facet(new FacetName("b"), "2") };

        var result = new FacetSet(buffer);
        buffer[0] = new Facet(new FacetName("z"), "9");

        result.Facets.Select(_ => _.Name.Value).ToArray().ShouldEqual(["a", "b"]);
        result.Key.Value.ShouldEqual("a=1;b=2");
    }

    static Facet[] Parse(string description)
    {
        if (description.Length == 0)
        {
            return [];
        }

        return [.. description.Split(',').Select(ParseFacet)];
    }

    static Facet ParseFacet(string pair)
    {
        var parts = pair.Split('=');
        return new Facet(new FacetName(parts[0]), parts[1]);
    }

    static Facet[] Reference(Facet[] facets) =>
        facets
            .Where(facet => facet.Value.IsSpecified)
            .GroupBy(facet => facet.Name)
            .Select(group => group.First())
            .OrderBy(facet => facet.Name.Value, StringComparer.Ordinal)
            .ThenBy(facet => facet.Value.Value, StringComparer.Ordinal)
            .ToArray();

    static string ReferenceKey(Facet[] facets) =>
        string.Join(';', facets.Select(facet => $"{Escape(facet.Name.Value)}={Escape(facet.Value.Value)}"));

    static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace("=", "\\=");
}
