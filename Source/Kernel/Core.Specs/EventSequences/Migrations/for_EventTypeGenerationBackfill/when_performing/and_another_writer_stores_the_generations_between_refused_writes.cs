// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_another_writer_stores_the_generations_between_refused_writes : given.a_backfill
{
    void Establish()
    {
        _eventNumbers = Enumerable.Range(0, 150).Select(number => (EventSequenceNumber)(ulong)number).ToArray();
        _writeResult = observed => observed.SequenceNumber.Value == 99 ? false : throw new IOException();
        var incomplete = _snapshot with { SequenceNumber = 99 };
        var complete = incomplete with { Content = new Dictionary<EventTypeGeneration, string>(incomplete.Content) { [3] = """{"renamed":"derived"}""" } };
        _sequence.GetStoredGenerations(99).Returns(incomplete, complete);
    }

    async Task Because() => await Perform();

    [Fact] void should_try_to_write_the_last_event() => _writes[^1].SequenceNumber.Value.ShouldEqual(149UL);
    [Fact] void should_report_the_refused_events_as_skipped() => ErrorMessages.ShouldContain(message => message.Contains(" 149 events ", StringComparison.Ordinal));
}
