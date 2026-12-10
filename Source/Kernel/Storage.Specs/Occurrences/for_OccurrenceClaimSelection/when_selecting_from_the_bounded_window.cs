// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences.for_OccurrenceClaimSelection;

public class when_selecting_from_the_bounded_window : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddDays(1);
    Occurrence[] _snapshot;

    void Establish() => _snapshot =
    [
        Pending("live", -80) with { State = OccurrenceState.Leased, LeaseExpiry = _now.AddSeconds(1) },
        Pending("retry", -70) with { NextAttempt = _now.AddSeconds(1) },
        Pending("scheduled", 0) with { Due = _now.AddSeconds(-50) },
        Pending("recorded", -40) with { NextAttempt = _now },
        Pending("tie-c", -30),
        Pending("expired", -60) with { State = OccurrenceState.Leased, LeaseExpiry = _now },
        Pending("tie-a", -30),
        Pending("tie-b", -30),
        Pending("tail", -20)
    ];

    [Theory]
    [InlineData(1, 5)]
    [InlineData(4, 5)]
    [InlineData(8, 5)]
    [InlineData(8, 2)]
    void should_match_the_full_snapshot(int max, int maxInFlight)
    {
        var leases = _snapshot.Where(occurrence => occurrence.State == OccurrenceState.Leased).ToArray();
        var window = OccurrenceClaimSelection.PendingWindow(leases.Length, max, maxInFlight);
        var pending = _snapshot.Where(occurrence => occurrence.State == OccurrenceState.Pending && (occurrence.NextAttempt is null || occurrence.NextAttempt <= _now))
            .OrderBy(OccurrenceClaimSelection.OrderOf).ThenBy(occurrence => occurrence.Id.Value, StringComparer.Ordinal).ToArray();
        var cutoff = pending.Take(window).LastOrDefault();
        var bounded = leases.Concat(pending.Where(occurrence => cutoff is not null && OccurrenceClaimSelection.OrderOf(occurrence) <= OccurrenceClaimSelection.OrderOf(cutoff))).ToArray();

        Assert.Equal(
            OccurrenceClaimSelection.Select(_snapshot, _now, max, maxInFlight).Select(occurrence => occurrence.Id),
            OccurrenceClaimSelection.Select(bounded, _now, max, maxInFlight).Select(occurrence => occurrence.Id));
    }

    [Fact] void should_use_due_before_a_later_recording() => OccurrenceClaimSelection.Select(_snapshot, _now, 2, 5)[^1].Id.Value.ShouldEqual("scheduled");
    [Fact] void should_reclaim_an_expired_lease_once_without_spare_capacity() => OccurrenceClaimSelection.Select(_snapshot, _now, 8, 2).Single().Id.Value.ShouldEqual("expired");

    static Occurrence Pending(string id, int recordedSeconds) => new(new(id), new("trigger"), OccurrenceKind.Application, "fingerprint", "{}", 1, _now.AddSeconds(recordedSeconds), null, null, OccurrenceState.Pending, 0, 0, null, null, null, null);
}
