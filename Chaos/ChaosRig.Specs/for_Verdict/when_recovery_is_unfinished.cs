// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace Cratis.Chronicle.Chaos.for_Verdict;

/// <summary>
/// Specifies the fate of liveness and durability findings when settling runs out of time.
/// </summary>
public class when_recovery_is_unfinished : given.a_snapshot
{
    static readonly DateTimeOffset _cutoff = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("delivery fence")]
    [InlineData("partition retry")]
    void should_report_liveness_as_inconclusive_until_recovery_is_eligible(string kind)
    {
        var deadline = new RecoveryDeadline(kind, _cutoff.AddSeconds(1));
        var result = Verdict.Compare(Input with
        {
            Settled = false,
            SettleCutoff = _cutoff,
            RecoveryDeadlines = [deadline],
            Observers = [],
            FailedPartitions = 1,
            Projections = [],
            Reductions = [],
            SideLedger = []
        });

        Assert.Equal(2, result.ExitCode);
        Assert.Equal(deadline, Assert.Single(result.PendingRecovery));
        Assert.NotEmpty(result.UnresolvedLiveness);
        Assert.Equal(1, result.ReducersBehind);
    }

    [Fact]
    void should_still_fail_for_unresolved_lag_after_the_deadline_has_elapsed()
    {
        var result = Verdict.Compare(Input with
        {
            Settled = false,
            SettleCutoff = _cutoff,
            RecoveryDeadlines = [new("delivery fence", _cutoff)],
            Observers = []
        });

        Assert.Equal(1, result.ExitCode);
    }

    [Theory]
    [InlineData("loss")]
    [InlineData("duplicate")]
    [InlineData("gap")]
    [InlineData("content")]
    void should_still_fail_for_event_log_violations_with_a_pending_fence(string finding)
    {
        var first = Input.Events[0];
        ObservedEvent[] events = finding switch
        {
            "loss" => [],
            "duplicate" => [first, first with { Sequence = 1 }],
            "gap" => [first with { Sequence = 1 }],
            _ => [first with { Payload = first.Payload + 1 }]
        };
        var result = Verdict.Compare(Input with
        {
            Settled = false,
            SettleCutoff = _cutoff,
            RecoveryDeadlines = [new("delivery fence", _cutoff.AddSeconds(1))],
            Events = events
        });

        Assert.Equal(1, result.ExitCode);
    }
}
