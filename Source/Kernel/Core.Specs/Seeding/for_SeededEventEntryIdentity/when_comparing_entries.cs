// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Seeding;

namespace Cratis.Chronicle.Seeding.for_SeededEventEntryIdentity;

public class when_comparing_entries
{
    const string Content = /*lang=json,strict*/ "{\"value\":1}";

    static SeededEventEntry Entry(IEnumerable<string>? tags, string content = Content) => new("source", "type", content, tags);

    [Fact] void should_treat_tags_in_another_order_as_equal() => Equal(Entry(["a", "b"]), Entry(["b", "a"])).ShouldBeTrue();
    [Fact] void should_treat_repeated_tags_as_one() => Equal(Entry(["a", "a", "b"]), Entry(["b", "a"])).ShouldBeTrue();
    [Fact] void should_treat_missing_and_empty_tags_as_equal() => Equal(Entry(null), Entry([])).ShouldBeTrue();
    [Fact] void should_tell_apart_different_tags() => Equal(Entry(["a"]), Entry(["b"])).ShouldBeFalse();
    [Fact] void should_tell_apart_a_subset_of_tags() => Equal(Entry(["a", "b"]), Entry(["a"])).ShouldBeFalse();
    [Fact] void should_tell_apart_different_content() => Equal(Entry(["a"]), Entry(["a"], /*lang=json,strict*/ "{\"value\":2}")).ShouldBeFalse();
    [Fact] void should_ignore_the_origin_and_owner() => Equal(Entry(["a"]), Entry(["a"]) with { Origin = SeedOrigin.Declared, Owner = "someone" }).ShouldBeTrue();
    [Fact] void should_hash_equal_entries_alike() => SeededEventEntryIdentity.Comparer.GetHashCode(Entry(["a", "a", "b"])).ShouldEqual(SeededEventEntryIdentity.Comparer.GetHashCode(Entry(["b", "a"])));

    static bool Equal(SeededEventEntry x, SeededEventEntry y) => SeededEventEntryIdentity.Comparer.Equals(x, y);
}
