// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Sequences.for_LargeReadWarnings;

public class when_a_reply_exceeds_the_event_threshold : given.a_warning_recorder
{
    void Because() => Reply(Event(43, "secret"), Event(48, "😀"));

    [Fact]
    void should_report_only_the_structured_read_metadata() => _logs.Single().ShouldEqual(new Dictionary<string, object?>
    {
        ["Operation"] = Operation,
        ["EventStore"] = "store",
        ["Namespace"] = "namespace",
        ["EventSequenceId"] = "sequence",
        ["RequestedFrom"] = 42UL,
        ["FirstSequenceNumber"] = 43UL,
        ["LastSequenceNumber"] = 48UL,
        ["EventCount"] = 2,
        ["ContentCharacters"] = 8L,
        ["EventSourceFiltered"] = true,
        ["EventTypesFiltered"] = false,
        ["SuppressedCount"] = 0L,
        ["SuppressedMaxEvents"] = 0,
        ["SuppressedMaxCharacters"] = 0L
    });

    [Fact]
    void should_count_one_large_reply_tagged_only_by_operation()
    {
        var (count, tags) = _counts.Single();
        count.ShouldEqual(1L);
        tags.Single().ShouldEqual(new KeyValuePair<string, object?>(WellKnownTelemetryAttributes.EventSequenceReadOperation, Operation));
    }
}
