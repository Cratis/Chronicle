// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live.and_the_rehearsal_is_merged.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// A rehearsal that sees production live holds production's events in its own event log. It receives a delivery of one
/// item and notes it, while production receives a delivery of another, which the rehearsal copies. Merging the rehearsal
/// brings only its own events to production, and every delivery is counted once.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_rehearsal_is_merged(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Rehearsed = $"rehearsed-{Guid.NewGuid():N}";
        public string Produced = $"produced-{Guid.NewGuid():N}";
        public Stock? ProducedInRehearsal;
        public Stock? RehearsedInProduction;
        public Stock? ProducedInProduction;
        public ulong ProductionCountBeforeMerge;
        public ulong ProductionCountAfterMerge;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Merged", allowMerge: true);
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(Rehearsed, new StockReceived(1));
            var last = await EventStore.EventLog.Append(Produced, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(last.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var merged = await EventStore.Branches.ForRehearsal("Merged");
            var inRehearsal = merged.Projections.GetHandlerFor<StockProjection>();

            var received = await merged.EventLog.Append(Rehearsed, new StockReceived(5));
            await inRehearsal.WaitTillReachesEventSequenceNumber(received.SequenceNumber);

            var produced = await EventStore.EventLog.Append(Produced, new StockReceived(5));
            await production.WaitTillReachesEventSequenceNumber(produced.SequenceNumber);

            // Numbering the note copies production's delivery into the rehearsal first.
            var noted = await merged.EventLog.Append(Rehearsed, new StockNoted("rehearsed"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(noted.SequenceNumber);
            ProducedInRehearsal = await merged.ReadModels.GetInstanceById<Stock>(Produced);

            var setup = (IChronicleSetupFixture)this;
            ProductionCountBeforeMerge = (await setup.GetEventLogStorage().GetCount()).Value;
            await EventStore.Branches.MergeRehearsal("Merged");
            ProductionCountAfterMerge = (await setup.GetEventLogStorage().GetCount()).Value;
            var tail = await setup.GetEventLogStorage().GetTailSequenceNumber();
            await production.WaitTillReachesEventSequenceNumber(tail.Value);
            RehearsedInProduction = await EventStore.ReadModels.GetInstanceById<Stock>(Rehearsed);
            ProducedInProduction = await EventStore.ReadModels.GetInstanceById<Stock>(Produced);
        }
    }

    [Fact] void should_see_production_s_delivery_in_the_rehearsal() => Context.ProducedInRehearsal!.Received.ShouldEqual(2);
    [Fact] void should_merge_only_the_rehearsal_s_own_events() => Context.ProductionCountAfterMerge.ShouldEqual(Context.ProductionCountBeforeMerge + 2);
    [Fact] void should_count_the_rehearsal_s_delivery_once_in_production() => Context.RehearsedInProduction!.Received.ShouldEqual(2);
    [Fact] void should_bring_the_rehearsal_s_note_to_production() => Context.RehearsedInProduction!.Note.ShouldEqual("rehearsed");
    [Fact] void should_count_production_s_own_delivery_once() => Context.ProducedInProduction!.Received.ShouldEqual(2);
}
