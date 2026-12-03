// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_a_reset_was_made_recently : given.a_connection
{
    readonly List<int> _extraResetsBeforeDue = [];

    protected override double Jitter => 0;

    async Task Because()
    {
        // Build up the pacing using session loss, which is independent of the refusal threshold.
        _policy.ReportSessionLost(CurrentId);
        foreach (var interval in new[] { 0.5, 1, 2 })
        {
            await NextId();
            _policy.ReportSessionLost(CurrentId);
            _clock.Advance(TimeSpan.FromMinutes(interval));
            await AwaitTimer();
        }

        foreach (var spacing in new[] { 4, 8, 15, 15 })
        {
            await NextId();
            var countBeforeRefusal = _resets.Count;
            RefuseForTwoMinutes();
            _clock.Advance(TimeSpan.FromMinutes(spacing - 2) - TimeSpan.FromSeconds(1));
            _extraResetsBeforeDue.Add(_resets.Count - countBeforeRefusal);
            _clock.Advance(TimeSpan.FromSeconds(1));
            await AwaitTimer();
        }
    }

    [Fact] void should_not_reset_early() => _extraResetsBeforeDue.ShouldEqual([0, 0, 0, 0]);
    [Fact] void should_double_spacing_to_the_ceiling_then_continue_resetting() => _resets.Select(reset => reset.Time.TotalMinutes)
        .ShouldEqual([0, 0.5, 1.5, 3.5, 7.5, 15.5, 30.5, 45.5]);
}
