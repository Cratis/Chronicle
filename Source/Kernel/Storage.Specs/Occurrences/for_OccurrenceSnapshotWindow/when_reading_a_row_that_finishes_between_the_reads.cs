// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences.for_OccurrenceSnapshotWindow;

public class when_reading_a_row_that_finishes_between_the_reads : Specification
{
    static Occurrence Create(string id, OccurrenceState state, int minutes) =>
        new(new(id), new("trigger"), OccurrenceKind.Application, "fingerprint", "{}", 1, DateTimeOffset.UnixEpoch.AddMinutes(minutes), null, null, state, 1, 1, "worker", null, null, null);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_return_the_row_once_as_finished(bool finishesBeforeTheCurrentRead)
    {
        var finished = false;
        Occurrence[] Terminal() => finished
            ? [Create("finishing", OccurrenceState.Completed, 3), Create("older", OccurrenceState.Completed, 1)]
            : [Create("older", OccurrenceState.Completed, 1)];
        IReadOnlyList<Occurrence> Current()
        {
            if (finishesBeforeTheCurrentRead) finished = true;
            IReadOnlyList<Occurrence> rows = finished ? [] : [Create("finishing", OccurrenceState.Leased, 3)];
            finished = true;
            return rows;
        }

        var result = await OccurrenceSnapshotWindow.Read(
            fetch => Task.FromResult<IReadOnlyList<Occurrence>>(Terminal().Take(fetch).ToArray()),
            () => Task.FromResult(Current()),
            1);

        result.Single().Id.Value.ShouldEqual("finishing");
        result.Single().State.ShouldEqual(OccurrenceState.Completed);
    }
}
