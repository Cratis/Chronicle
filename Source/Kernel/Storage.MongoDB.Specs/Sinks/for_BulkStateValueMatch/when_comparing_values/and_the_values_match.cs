// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateValueMatch.when_comparing_values;

public class and_the_values_match
{
    [Theory]
    [InlineData("region", "number", false)]
    [InlineData("region", "number", true)]
    [InlineData("Region", "Number", false)]
    public void should_match_composites_with_the_same_members(string regionMember, string numberMember, bool reverseOrder)
    {
        var stored = new { region = "north", number = 1 }.AsExpandoObject();
        IDictionary<string, object?> lookup = new ExpandoObject();
        if (reverseOrder)
        {
            lookup[numberMember] = 1;
            lookup[regionMember] = "north";
        }
        else
        {
            lookup[regionMember] = "north";
            lookup[numberMember] = 1;
        }

        BulkStateValueMatch.ValuesAreEqual(stored, lookup).ShouldBeTrue();
    }

    [Fact] void should_match_a_guid_with_its_text()
    {
        var guid = Guid.NewGuid();
        BulkStateValueMatch.ValuesAreEqual(guid, guid.ToString()).ShouldBeTrue();
    }
}
