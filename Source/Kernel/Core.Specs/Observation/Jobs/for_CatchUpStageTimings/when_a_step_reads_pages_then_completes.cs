// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpStageTimings;

public class when_a_step_reads_pages_then_completes : Specification
{
    CatchUpStageTotals _totals;

    async Task Because()
    {
        var cursor = Substitute.For<IEventCursor>();
        var moves = 0;
        cursor.MoveNext().Returns(_ => Task.FromResult(++moves <= 2));
        cursor.Current.Returns([default!, default!, default!]);

        using var timings = new CatchUpStageTimings(totals => _totals = totals);
        while (await timings.MoveNext(cursor))
        {
        }
    }

    [Fact] void should_report_the_pages_read() => _totals.Pages.ShouldEqual(2);
    [Fact] void should_report_the_events_read() => _totals.Events.ShouldEqual(6);
    [Fact] void should_report_non_negative_stage_times() => (_totals.ReadMilliseconds >= 0 && _totals.DeliverMilliseconds >= 0).ShouldBeTrue();
}
