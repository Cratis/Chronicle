// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_no_generation_is_registered_during_the_scan : given.a_backfill
{
    async Task Because() => await Perform();

    [Fact] async Task should_scan_the_events_once() => await VerifyScansFromTheBeginning(1);
    [Fact] void should_reopen_before_reading_the_definition() => _calls[0].ShouldEqual("scan:False");
    [Fact] void should_close_once_before_the_final_definition_read() => _calls.Skip(1).ShouldEqual(["definition", "definition", "scan:True", "definition"]);
    [Fact] void should_report_success() => _result.TryGetError(out _).ShouldBeFalse();
}
