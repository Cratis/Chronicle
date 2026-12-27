// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateValueMatch;

public class when_matching_times_as_text : Specification
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    void should_match_the_text_kept_for_a_time(bool composite, bool concept)
    {
        var time = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1_230_001));
        const string stored = "08:30:00.1230001";
        var typedTime = concept ? (object)new TimeConcept(time) : time;
        var value = composite ? new Dictionary<string, object?> { ["at"] = typedTime } : typedTime;
        var target = composite ? (object)new Dictionary<string, object?> { ["at"] = stored } : stored;

        BulkStateValueMatch.ValuesAreEqual(value, target, TimeOfDayFormat.Text).ShouldBeTrue();
    }

    sealed record TimeConcept(TimeOnly Value) : ConceptAs<TimeOnly>(Value);
}
