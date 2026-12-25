// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using context = Cratis.Chronicle.Kernel.Integration.Statistics.for_EventTypeStatisticsProjection.when_upgrading_statistics_with_only_a_count.and_the_store_is_on_mongodb.context;
using ObserverRunningState = Cratis.Chronicle.Concepts.Observation.ObserverRunningState;

namespace Cratis.Chronicle.Kernel.Integration.Statistics.for_EventTypeStatisticsProjection.when_upgrading_statistics_with_only_a_count;

[Collection(given.StatisticsUpgradeCollection.Name)]
public class and_the_store_is_on_mongodb(context context) : Given<context>(context)
{
    public class context(given.StatisticsUpgradeFixture fixture) : given.a_store_with_statistics_counted_by_an_earlier_kernel(fixture)
    {
        protected override bool UseSqlite => false;
    }

    [Fact] void should_have_counted_every_event_before_the_upgrade() => Context.CountBeforeUpgrade.ShouldEqual(context.EventsBeforeUpgrade);
    [Fact] void should_append_while_the_replay_runs() => Context.StateWhileAppending.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_count_every_event_once_after_the_replay() => Context.CountAfterReplay.ShouldEqual(context.EventsBeforeUpgrade + context.EventsDuringReplay);
    [Fact] void should_keep_counting_from_the_replayed_totals() => Context.CountAfterNextEvent.ShouldEqual(context.EventsBeforeUpgrade + context.EventsDuringReplay + 1);
}
