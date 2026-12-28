// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_recording_the_closed_scan_fails : given.a_backfill
{
    void Establish() => _recordScanClosed = closed => closed
        ? throw new GenerationBackfillScanCouldNotBeRecorded(TypeId)
        : Task.CompletedTask;

    async Task Because() => await Perform();

    [Fact] void should_fail_the_backfill() => ErrorMessages.ShouldContain(message => message.Contains(nameof(GenerationBackfillScanCouldNotBeRecorded), StringComparison.Ordinal));
    [Fact] void should_not_read_the_definition_again() => _calls.Count(call => call == "definition").ShouldEqual(2);
}
