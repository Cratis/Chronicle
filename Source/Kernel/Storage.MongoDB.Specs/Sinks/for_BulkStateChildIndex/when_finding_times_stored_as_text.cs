// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex;

public class when_finding_times_stored_as_text : an_index_over_a_cache
{
    const string StoredTime = "08:30:00.1230001";
    static readonly TimeOnly _time = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1_230_001));

    void Establish()
    {
        index = new(TimeOfDayFormat.Text);
        Put("typed", Doc(("children", Items(Doc(("at", _time))))));
        Put("text", Doc(("children", Items(Doc(("at", StoredTime))))));
        Put("concept", Doc(("children", Items(Doc(("at", new TimeConcept(_time)))))));
        Put("composite", Doc(("children", Items(Doc(("key", Doc(("at", _time))))))));
    }

    [Theory]
    [InlineData(true, false, 0L, true)]
    [InlineData(false, false, 0L, true)]
    [InlineData(false, true, 0L, true)]
    [InlineData(false, false, 1L, false)]
    void should_find_the_cached_occurrences_of_the_exact_time(bool lookupAsText, bool lookupAsConcept, long extraTicks, bool matches)
    {
        var time = _time.Add(TimeSpan.FromTicks(extraTicks));
        var typed = lookupAsConcept ? (object)new TimeConcept(time) : time;
        var lookup = lookupAsText ? StoredTime : typed;
        string[] expected = matches ? ["concept", "text", "typed"] : [];

        Find("children.at", lookup).Order(StringComparer.Ordinal).ShouldEqual(expected);
    }

    [Fact] void should_find_a_composite_key_by_the_stored_text() => Find("children.key", Doc(("at", StoredTime))).ShouldContainOnly("composite");

    sealed record TimeConcept(TimeOnly Value) : ConceptAs<TimeOnly>(Value);
}
