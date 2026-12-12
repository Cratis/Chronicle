// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateValueMatch.when_comparing_values;

public class and_the_values_do_not_match
{
    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void should_not_match_composites_with_different_members_or_values(int number, bool addMember)
    {
        var stored = new { region = "north", number = 1 }.AsExpandoObject();
        IDictionary<string, object?> lookup = new { region = "north", number }.AsExpandoObject();
        if (addMember)
        {
            lookup["building"] = "annex";
        }

        ShouldNotMatchInEitherDirection(stored, lookup);
    }

    [Fact] void should_not_match_a_composite_with_a_scalar_with_the_same_text()
    {
        var key = new { number = 1 }.AsExpandoObject();
        ShouldNotMatchInEitherDirection(key, typeof(System.Dynamic.ExpandoObject).FullName!);
    }

    [Fact] void should_not_match_a_composite_with_equivalent_json_text() =>
        ShouldNotMatchInEitherDirection(new { number = 1 }.AsExpandoObject(), """{"number":1}""");

    static void ShouldNotMatchInEitherDirection(object first, object second)
    {
        BulkStateValueMatch.ValuesAreEqual(first, second).ShouldBeFalse();
        BulkStateValueMatch.ValuesAreEqual(second, first).ShouldBeFalse();
    }
}
