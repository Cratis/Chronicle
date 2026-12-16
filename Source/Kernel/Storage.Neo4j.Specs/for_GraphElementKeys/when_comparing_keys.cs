// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j.for_GraphElementKeys;

public class when_comparing_keys : Specification
{
    static readonly DateTimeOffset _instant = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact] void should_equal_an_integral_double_and_a_long_of_the_same_value() => Same(1L, 1.0).ShouldBeTrue();
    [Fact] void should_not_equal_a_fractional_double_and_a_long() => Same(1.5, 1L).ShouldBeFalse();
    [Fact] void should_not_equal_a_double_out_of_the_range_of_a_long() => Same(1e300, 1L).ShouldBeFalse();
    [Fact] void should_not_equal_a_string_and_a_long() => Same("1", 1L).ShouldBeFalse();
    [Fact] void should_not_equal_strings_that_differ_in_case() => Same("a", "A").ShouldBeFalse();
    [Fact] void should_equal_lists_with_equal_items() => Same(new List<object?> { 1L, "a" }, new List<object?> { 1.0, "a" }).ShouldBeTrue();
    [Fact] void should_not_equal_lists_of_different_length() => Same(new List<object?> { 1L }, new List<object?> { 1L, 2L }).ShouldBeFalse();
    [Fact] void should_not_equal_the_same_instant_at_different_offsets() => Same(_instant, _instant.ToOffset(TimeSpan.FromHours(2))).ShouldBeFalse();
    [Fact] void should_equal_the_same_instant_at_the_same_offset() => Same(_instant, new DateTimeOffset(_instant.DateTime, _instant.Offset)).ShouldBeTrue();
    [Fact] void should_recognize_a_nan_key_nested_in_a_list() => GraphKeyComparer.HoldsNaN(new List<object?> { 1L, new List<object?> { double.NaN } }).ShouldBeTrue();
    [Fact] void should_not_recognize_an_ordinary_key_as_nan() => GraphKeyComparer.HoldsNaN("a").ShouldBeFalse();
    [Fact] void should_not_equal_different_instants() => Same(_instant, _instant.AddTicks(1)).ShouldBeFalse();

    static bool Same(object first, object second) =>
        GraphKeyComparer.Instance.Equals(first, second) &&
        GraphKeyComparer.Instance.GetHashCode(first) == GraphKeyComparer.Instance.GetHashCode(second);
}
