// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_one_migration_throws : given.a_backfill
{
    const string PrivateDetail = "not-for-diagnostics";
    int _attempts;

    void Establish()
    {
        EventSequenceId laterSequence = "orders";
        _listedSequences = [laterSequence];
        RegisterSequence(laterSequence);
        _eventNumbers = [0, 1];
        _migrationFailure = () => ++_attempts == 1 ? new InvalidOperationException(PrivateDetail) : null;
    }

    async Task Because() => await Perform();

    [Fact] void should_write_later_events_in_both_sequences() => _writes.Select(write => write.SequenceNumber.Value).SequenceEqual([1UL, 0UL, 1UL]).ShouldBeTrue();
    [Fact] void should_report_the_skipped_event() => ErrorMessages.ShouldContain(message => message.Contains($"{EventSequenceId.Log}#0", StringComparison.Ordinal));
    [Fact] void should_omit_private_details_from_the_job_error() => ErrorMessages.All(message => !message.Contains(PrivateDetail, StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_omit_private_details_from_the_log() => _logger.Entries.All(entry => entry.Exception is null && !entry.Message.Contains(PrivateDetail, StringComparison.Ordinal)).ShouldBeTrue();
}
