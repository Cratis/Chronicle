// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_production_changes_an_event_a_rehearsal_copied.and_it_is_revised.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_production_changes_an_event_a_rehearsal_copied;

/// <summary>
/// A rehearsal holds its own copy of an item, and production's note on it reached that copy. Production then revises
/// the note: the rehearsal's copy of the event is revised too, and its read model shows the revised note.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_it_is_revised(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Held = $"held-{Guid.NewGuid():N}";
        public string Other = $"other-{Guid.NewGuid():N}";
        public Stock? HeldBeforeTheRevision;
        public Stock? HeldAfterTheRevision;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Revised");
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            var first = await EventStore.EventLog.Append(Held, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(first.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var rehearsal = await EventStore.Branches.ForRehearsal("Revised");
            var inRehearsal = rehearsal.Projections.GetHandlerFor<StockProjection>();

            var taken = await rehearsal.EventLog.Append(Held, new StockReceived(2));
            await inRehearsal.WaitTillReachesEventSequenceNumber(taken.SequenceNumber);
            var note = await EventStore.EventLog.Append(Held, new StockNoted("counted twice"));
            await production.WaitTillReachesEventSequenceNumber(note.SequenceNumber);
            var next = await rehearsal.EventLog.Append(Other, new StockNoted("counted"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(next.SequenceNumber);
            HeldBeforeTheRevision = await rehearsal.ReadModels.GetInstanceById<Stock>(Held);

            await EventStore.EventLog.Revise(note.SequenceNumber, new StockNoted("counted once"));
            HeldAfterTheRevision = await ScopedReplays.WaitFor(() => rehearsal.ReadModels.GetInstanceById<Stock>(Held), _ => _.Note == "counted once");
        }
    }

    [Fact] void should_have_applied_production_s_note_in_the_rehearsal_before() => Context.HeldBeforeTheRevision!.Note.ShouldEqual("counted twice");
    [Fact] void should_apply_the_revised_note_in_the_rehearsal() => Context.HeldAfterTheRevision!.Note.ShouldEqual("counted once");
    [Fact] void should_keep_the_rehearsal_s_own_change() => Context.HeldAfterTheRevision!.Received.ShouldEqual(2);
}
