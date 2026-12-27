// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_storage_refuses_single_writes : given.a_backfill
{
    const int Refused = EventTypeGenerationBackfill.MaximumRefusedWritesInARow;

    void Establish()
    {
        _eventNumbers = Enumerable.Range(0, (Refused * 2) + 1).Select(number => (EventSequenceNumber)(ulong)number).ToArray();
        _writeResult = observed => observed.SequenceNumber.Value % 2 == 0 ? true : throw new IOException();
    }

    async Task Because() => await Perform();

    [Fact] void should_try_to_write_every_event() => _writes.Count.ShouldEqual((Refused * 2) + 1);
    [Fact] void should_report_the_total() => ErrorMessages.ShouldContain(message => message.Contains($" {Refused} events ", StringComparison.Ordinal));
    [Fact] void should_list_only_the_refused_events() =>
        Regex.Matches(string.Join(' ', ErrorMessages), $"{Regex.Escape(EventSequenceId.Log.Value)}#([0-9]+)", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .SequenceEqual(Enumerable.Range(0, Refused).Select(index => (index * 2) + 1)).ShouldBeTrue();
}
