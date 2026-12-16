// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;

namespace Cratis.Chronicle.Patterns.for_FacetSetGenerator.when_generating;

public class from_six_facets : Specification
{
    Facet[] _facets;
    FacetSet _source;
    IEnumerable<FacetSet> _result;

    void Establish()
    {
        _facets = [.. new[] { "a", "b", "c", "d", "e", "f" }.Select(name => new Facet(new FacetName(name), name.ToUpperInvariant()))];
        _source = new FacetSet(_facets);
    }

    void Because() => _result = new FacetSetGenerator().Generate(_source, 3);

    [Fact] void should_produce_every_combination_up_to_the_cap() => _result.Count().ShouldEqual(41);
    [Fact] void should_produce_distinct_combinations() => _result.Select(_ => _.Key).Distinct().Count().ShouldEqual(41);

    [Fact]
    void should_produce_the_keys_a_slow_path_construction_gives()
    {
        var expected = new List<string>();
        for (var mask = 1; mask < 1 << _facets.Length; mask++)
        {
            var chosen = _facets.Where((_, index) => (mask & (1 << index)) != 0).Reverse().ToArray();
            if (chosen.Length <= 3)
            {
                expected.Add(new FacetSet([.. chosen, new Facet(chosen[0].Name, "ignored")]).Key.Value);
            }
        }

        _result.Select(_ => _.Key.Value).Order(StringComparer.Ordinal).ToArray()
            .ShouldEqual([.. expected.Order(StringComparer.Ordinal)]);
    }
}
