// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_write_keeps_conflicting : given.a_backfill
{
    void Establish()
    {
        _writeResult = _ => false;
    }

    async Task Because() => await Perform();

    [Fact] void should_stop_after_one_retry() => _writes.Count.ShouldEqual(2);
    [Fact] void should_not_report_success() => _result.TryGetError(out _).ShouldBeTrue();
    [Fact] void should_name_the_event() =>
        (_result.TryGetError(out var error) ? error.ErrorMessages : []).ShouldContain(message => message.Contains($"{EventSequenceId.Log}#0", StringComparison.Ordinal));
}
