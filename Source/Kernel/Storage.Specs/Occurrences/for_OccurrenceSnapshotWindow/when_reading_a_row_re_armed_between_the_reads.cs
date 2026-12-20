// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences.for_OccurrenceSnapshotWindow;

public class when_reading_a_row_re_armed_between_the_reads : Specification
{
    Occurrence[] _result;

    static Occurrence Create(string id, OccurrenceState state, int minutes) =>
        new(new(id), new("trigger"), OccurrenceKind.Application, "fingerprint", "{}", 1, DateTimeOffset.UnixEpoch.AddMinutes(minutes), null, null, state, 1, 1, "worker", null, null, null);

    async Task Because()
    {
        Occurrence[] terminal =
        [
            Create("re-armed", OccurrenceState.Quarantined, 3),
            Create("newest-other", OccurrenceState.Completed, 2),
            Create("older", OccurrenceState.Completed, 1)
        ];
        var rearmed = false;
        _result = await OccurrenceSnapshotWindow.Read(
            fetch => Task.FromResult<IReadOnlyList<Occurrence>>(terminal.Where(occurrence => !rearmed || occurrence.Id.Value != "re-armed").Take(fetch).ToArray()),
            () =>
            {
                rearmed = true;
                return Task.FromResult<IReadOnlyList<Occurrence>>([Create("re-armed", OccurrenceState.Pending, 3)]);
            },
            1);
    }

    [Fact] void should_return_the_row_once_as_live() => _result.Count(occurrence => occurrence.Id.Value == "re-armed").ShouldEqual(1);
    [Fact] void should_still_fill_the_terminal_slot_with_the_next_newest_row() => _result.Select(occurrence => occurrence.Id.Value).ShouldContainOnly("re-armed", "newest-other");
}
