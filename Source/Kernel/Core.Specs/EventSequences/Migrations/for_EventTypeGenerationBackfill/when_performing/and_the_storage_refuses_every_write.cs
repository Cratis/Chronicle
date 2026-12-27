// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_storage_refuses_every_write : given.a_backfill
{
    const int Limit = EventTypeGenerationBackfill.MaximumRefusedWritesInARow;
    const int FailedMigrations = 2;
    IEventSequenceStorage _laterSequence;
    int _migrations;

    void Establish()
    {
        EventSequenceId laterSequence = "orders";
        _listedSequences = [laterSequence];
        _laterSequence = RegisterSequence(laterSequence);

        // The limit is reached in the second sequence, so the count has to carry over from the first.
        _eventNumbers = Enumerable.Range(0, Limit - 10).Select(number => (EventSequenceNumber)(ulong)number).ToArray();
        _migrationFailure = () => ++_migrations is 5 or 6 ? new InvalidOperationException() : null;
        _writeResult = _ => throw new IOException("not-for-diagnostics");
    }

    async Task Because() => await Perform();

    [Fact] void should_stop_after_the_limit() => _writes.Count.ShouldEqual(Limit);
    [Fact] void should_not_count_events_that_could_not_be_migrated() => _migrations.ShouldEqual(Limit + FailedMigrations);
    [Fact] async Task should_not_read_the_remaining_events() => await _laterSequence.DidNotReceive().GetStoredGenerations(10 + FailedMigrations);
    [Fact] void should_report_that_the_storage_refuses_writes() => ErrorMessages.ShouldContain(message => message.Contains($"the storage refused {Limit} writes in a row ({nameof(IOException)})", StringComparison.Ordinal));
    [Fact] void should_not_list_any_event() => ErrorMessages.All(message => !message.Contains('#', StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_omit_private_details() => ErrorMessages.All(message => !message.Contains("not-for-diagnostics", StringComparison.Ordinal)).ShouldBeTrue();
}
