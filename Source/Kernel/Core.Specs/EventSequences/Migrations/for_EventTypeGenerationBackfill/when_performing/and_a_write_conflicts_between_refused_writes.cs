// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_a_write_conflicts_between_refused_writes : given.a_backfill
{
    void Establish()
    {
        _eventNumbers = Enumerable.Range(0, 150).Select(number => (EventSequenceNumber)(ulong)number).ToArray();
        _writeResult = observed => observed.SequenceNumber.Value == 99 ? false : throw new IOException();
    }

    async Task Because() => await Perform();

    [Fact] void should_stop_at_the_next_refused_write() => _writes[^1].SequenceNumber.Value.ShouldEqual(100UL);
    [Fact] void should_report_that_the_storage_refuses_writes() => ErrorMessages.ShouldContain(message => message.Contains("the storage refused 100 writes in a row", StringComparison.Ordinal));
}
