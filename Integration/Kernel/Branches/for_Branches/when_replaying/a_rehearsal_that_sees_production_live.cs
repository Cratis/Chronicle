// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying.a_rehearsal_that_sees_production_live.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying;

/// <summary>
/// A rehearsal holds its own copy of one item and reads production's version of another, and production's deliveries
/// reached both. Replaying its projection rebuilds its read model from its whole event log - production's events up to
/// its first own event, then its own events and the copies of production's later events - and gives the same result.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class a_rehearsal_that_sees_production_live(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Held = $"held-{Guid.NewGuid():N}";
        public string Untouched = $"untouched-{Guid.NewGuid():N}";
        public string Other = $"other-{Guid.NewGuid():N}";
        public Stock? HeldLive;
        public Stock? UntouchedLive;
        public Stock? HeldReplayed;
        public Stock? UntouchedReplayed;
        public Stock? OtherReplayed;
        public Stock? HeldInProduction;
        public bool HeldItsOwnUntouchedBeforeTheReplay;
        public bool HoldsItsOwnUntouchedAfterTheReplay;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Replayed");
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(Held, new StockReceived(1));
            var last = await EventStore.EventLog.Append(Untouched, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(last.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var rehearsal = await EventStore.Branches.ForRehearsal("Replayed");
            var inRehearsal = rehearsal.Projections.GetHandlerFor<StockProjection>();
            var replays = new ScopedReplays(Services, rehearsal, production.Id.Value);

            var noted = await rehearsal.EventLog.Append(Held, new StockNoted("held back"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(noted.SequenceNumber);
            await EventStore.EventLog.Append(Held, new StockReceived(5));
            var received = await EventStore.EventLog.Append(Untouched, new StockReceived(5));
            await production.WaitTillReachesEventSequenceNumber(received.SequenceNumber);
            var next = await rehearsal.EventLog.Append(Other, new StockNoted("counted"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(next.SequenceNumber);
            HeldLive = await rehearsal.ReadModels.GetInstanceById<Stock>(Held);
            UntouchedLive = await rehearsal.ReadModels.GetInstanceById<Stock>(Untouched);
            HeldItsOwnUntouchedBeforeTheReplay = await replays.HoldsItsOwn(Untouched);

            await replays.Replay();
            await replays.WaitTillReplayed(() => replays.HoldsItsOwn(Untouched));
            HoldsItsOwnUntouchedAfterTheReplay = await replays.HoldsItsOwn(Untouched);
            HeldReplayed = await rehearsal.ReadModels.GetInstanceById<Stock>(Held);
            UntouchedReplayed = await rehearsal.ReadModels.GetInstanceById<Stock>(Untouched);
            OtherReplayed = await rehearsal.ReadModels.GetInstanceById<Stock>(Other);
            HeldInProduction = await EventStore.ReadModels.GetInstanceById<Stock>(Held);
        }
    }

    [Fact] void should_read_production_s_version_of_the_untouched_item_before_the_replay() => Context.HeldItsOwnUntouchedBeforeTheReplay.ShouldBeFalse();
    [Fact] void should_rebuild_every_item_it_sees_in_its_own_read_model() => Context.HoldsItsOwnUntouchedAfterTheReplay.ShouldBeTrue();
    [Fact] void should_count_the_held_item_s_deliveries_as_it_did_live() => Context.HeldReplayed!.Received.ShouldEqual(Context.HeldLive!.Received);
    [Fact] void should_keep_its_note_on_the_held_item() => Context.HeldReplayed!.Note.ShouldEqual("held back");
    [Fact] void should_count_the_untouched_item_s_deliveries_as_it_did_live() => Context.UntouchedReplayed!.Received.ShouldEqual(Context.UntouchedLive!.Received);
    [Fact] void should_count_every_delivery_once() => Context.UntouchedReplayed!.Received.ShouldEqual(2);
    [Fact] void should_rebuild_its_own_item() => Context.OtherReplayed!.Note.ShouldEqual("counted");
    [Fact] void should_keep_the_rehearsal_s_change_away_from_production() => Context.HeldInProduction!.Note.ShouldBeNull();
}
