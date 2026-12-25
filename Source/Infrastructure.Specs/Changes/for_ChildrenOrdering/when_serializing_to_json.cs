// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Changes.for_ChildrenOrdering;

public class when_serializing_to_json : Specification
{
    string _before;
    string _json;

    void Establish() => _before = JsonSerializer.Serialize(ChildrenOrdering.Append);

    void Because() => _json = JsonSerializer.Serialize(ChildrenOrdering.Append with { KeepsEveryTimeOfDayDigit = true });

    [Fact] void should_not_change_with_how_the_store_keeps_times_of_day() => _json.ShouldEqual(_before);
    [Fact] void should_leave_out_how_the_store_keeps_times_of_day() => _json.ShouldNotContain(nameof(ChildrenOrdering.KeepsEveryTimeOfDayDigit));
}
