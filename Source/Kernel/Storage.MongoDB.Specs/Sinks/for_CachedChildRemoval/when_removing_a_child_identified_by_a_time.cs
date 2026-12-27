// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_CachedChildRemoval;

public class when_removing_a_child_identified_by_a_time : Specification
{
    const string StoredTime = "08:30:00.1230001";
    static readonly TimeOnly _time = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1_230_001));

    [Theory]
    [InlineData(TimeOfDayFormat.Text, false, true, 0L, true)]
    [InlineData(TimeOfDayFormat.Text, true, false, 0L, true)]
    [InlineData(TimeOfDayFormat.Text, true, false, 1L, false)]
    [InlineData(TimeOfDayFormat.Date, false, false, 0L, true)]
    [InlineData(TimeOfDayFormat.Date, false, true, 0L, false)]
    void should_remove_only_the_child_the_store_removes(TimeOfDayFormat format, bool cachedAsText, bool keyAsText, long extraTicks, bool removed)
    {
        object cached = cachedAsText ? StoredTime : _time;
        object key = keyAsText ? StoredTime : _time.Add(TimeSpan.FromTicks(extraTicks));

        Remove(cached, key, format).ShouldEqual(removed);
    }

    [Fact]
    void should_keep_a_child_whose_other_identifier_only_reads_the_same()
    {
        var identifier = Guid.Parse("7a7f8f3c-4a43-4f0e-9d0b-0d5a3a1f6c11");

        Remove(identifier, identifier.ToString(), TimeOfDayFormat.Text).ShouldBeFalse();
    }

    static bool Remove(object cached, object key, TimeOfDayFormat format)
    {
        var children = new List<ExpandoObject> { Document("at", cached) };
        var reported = CachedChildRemoval.Remove(Document("items", children), new ChildRemovedFromAll("[items]", "at", key, ArrayIndexers.NoIndexers), format);
        (children.Count == 0).ShouldEqual(reported);
        return reported;
    }

    static ExpandoObject Document(string property, object value)
    {
        var document = new ExpandoObject();
        ((IDictionary<string, object?>)document)[property] = value;
        return document;
    }
}
