// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceWakeState;

public class when_computing_from_occurrences : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddHours(1);
    OccurrenceWakeState _state;

    static Occurrence Create(string id, OccurrenceState state, DateTimeOffset? nextAttempt = null, DateTimeOffset? expiry = null) =>
        new(new(id), new("trigger"), OccurrenceKind.Application, "fingerprint", "{}", 1, DateTimeOffset.UnixEpoch, null, null, state, 1, 1, "worker", expiry, null, nextAttempt);

    void Because()
    {
        Occurrence[] occurrences =
        [
            Create("pending-now", OccurrenceState.Pending),
            Create("retry-due-exactly", OccurrenceState.Pending, _now),
            Create("retry-later", OccurrenceState.Pending, _now.AddMinutes(5)),
            Create("lease-expired-exactly", OccurrenceState.Leased, expiry: _now),
            Create("lease-live", OccurrenceState.Leased, expiry: _now.AddMinutes(2)),
            Create("done", OccurrenceState.Completed)
        ];
        _state = OccurrenceWakeState.From(occurrences, _now);
    }

    [Fact] void should_count_due_pending_and_expired_leases_inclusively() => _state.Claimable.ShouldEqual(3);
    [Fact] void should_report_the_earliest_future_instant() => _state.NextWake.ShouldEqual(_now.AddMinutes(2));
}
