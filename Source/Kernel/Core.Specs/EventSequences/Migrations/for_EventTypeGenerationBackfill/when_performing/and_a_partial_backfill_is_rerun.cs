// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_a_partial_backfill_is_rerun : given.a_backfill
{
    int _attempts;
    int _writesAfterFirstRun;

    void Establish()
    {
        _eventNumbers = [0, 1];
        var complete = _snapshot with
        {
            SequenceNumber = 1,
            Content = new Dictionary<EventTypeGeneration, string>(_snapshot.Content) { [3] = """{"renamed":"original"}""" }
        };
        _sequence.GetStoredGenerations(1).Returns(_ => _writes.Exists(write => write.SequenceNumber == 1) ? complete : _snapshot with { SequenceNumber = 1 });
        _migrationFailure = () => ++_attempts == 1 ? new InvalidOperationException() : null;
    }

    async Task Because()
    {
        // Capture a partial run, then perform the explicit operator rerun.
        await Perform();
        _writesAfterFirstRun = _writes.Count;
        await Perform();
    }

    [Fact] void should_complete_on_rerun() => _result.TryGetError(out _).ShouldBeFalse();
    [Fact] void should_only_write_the_previously_skipped_event_on_rerun() => _writes.Skip(_writesAfterFirstRun).Select(write => write.SequenceNumber.Value).ShouldContainOnly(0UL);
}
