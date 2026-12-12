// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live.and_production_changes_what_the_rehearsal_holds.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// A rehearsal sees production live. The rehearsal puts a note on one item, so it holds its own copy of it, and leaves
/// another alone. Production then receives a delivery of both. The rehearsal sees production's delivery applied on top of
/// its own change to the item it holds, and production's version of the other.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_production_changes_what_the_rehearsal_holds(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Held = $"held-{Guid.NewGuid():N}";
        public string Untouched = $"untouched-{Guid.NewGuid():N}";
        public string Other = $"other-{Guid.NewGuid():N}";
        public Stock? HeldInRehearsal;
        public Stock? UntouchedInRehearsal;
        public Stock? HeldInProduction;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Live");
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(Held, new StockReceived(1));
            var last = await EventStore.EventLog.Append(Untouched, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(last.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var live = await EventStore.Branches.ForRehearsal("Live");
            var inRehearsal = live.Projections.GetHandlerFor<StockProjection>();

            var noted = await live.EventLog.Append(Held, new StockNoted("held back"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(noted.SequenceNumber);

            await EventStore.EventLog.Append(Held, new StockReceived(5));
            var received = await EventStore.EventLog.Append(Untouched, new StockReceived(5));
            await production.WaitTillReachesEventSequenceNumber(received.SequenceNumber);

            // The rehearsal copies production's events before it numbers its next one, so once the rehearsal's
            // projection has handled its next event it has handled production's events too.
            var next = await live.EventLog.Append(Other, new StockNoted("counted"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(next.SequenceNumber);

            HeldInRehearsal = await live.ReadModels.GetInstanceById<Stock>(Held);
            UntouchedInRehearsal = await live.ReadModels.GetInstanceById<Stock>(Untouched);
            HeldInProduction = await EventStore.ReadModels.GetInstanceById<Stock>(Held);
        }
    }

    [Fact] void should_apply_production_s_change_on_top_of_the_rehearsal_s_copy() => Context.HeldInRehearsal!.Received.ShouldEqual(2);
    [Fact] void should_keep_the_rehearsal_s_own_change() => Context.HeldInRehearsal!.Note.ShouldEqual("held back");
    [Fact] void should_read_production_s_version_of_what_the_rehearsal_did_not_copy() => Context.UntouchedInRehearsal!.Received.ShouldEqual(2);
    [Fact] void should_keep_the_rehearsal_s_change_away_from_production() => Context.HeldInProduction!.Note.ShouldBeNull();
    [Fact] void should_apply_production_s_change_once_in_production() => Context.HeldInProduction!.Received.ShouldEqual(2);
}
