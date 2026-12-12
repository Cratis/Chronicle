// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_production_changes_an_event_a_rehearsal_copied.and_it_is_redacted.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_production_changes_an_event_a_rehearsal_copied;

/// <summary>
/// A rehearsal holds its own copy of an item, and production's next delivery of it reached that copy. Production then
/// redacts the delivery: the rehearsal's copy of the event is redacted too, and its read model no longer counts it.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_it_is_redacted(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Held = $"held-{Guid.NewGuid():N}";
        public string Other = $"other-{Guid.NewGuid():N}";
        public Stock? HeldBeforeTheRedaction;
        public Stock? HeldAfterTheRedaction;
        public Stock? HeldInProduction;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Redacted");
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            var first = await EventStore.EventLog.Append(Held, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(first.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var rehearsal = await EventStore.Branches.ForRehearsal("Redacted");
            var inRehearsal = rehearsal.Projections.GetHandlerFor<StockProjection>();

            var noted = await rehearsal.EventLog.Append(Held, new StockNoted("held back"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(noted.SequenceNumber);
            var delivery = await EventStore.EventLog.Append(Held, new StockReceived(5));
            await production.WaitTillReachesEventSequenceNumber(delivery.SequenceNumber);
            var next = await rehearsal.EventLog.Append(Other, new StockNoted("counted"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(next.SequenceNumber);
            HeldBeforeTheRedaction = await rehearsal.ReadModels.GetInstanceById<Stock>(Held);

            await EventStore.EventLog.Redact(delivery.SequenceNumber, "Delivered to the wrong warehouse");
            HeldAfterTheRedaction = await ScopedReplays.WaitFor(() => rehearsal.ReadModels.GetInstanceById<Stock>(Held), _ => _.Received == 1);
            HeldInProduction = await ScopedReplays.WaitFor(() => EventStore.ReadModels.GetInstanceById<Stock>(Held), _ => _.Received == 1);
        }
    }

    [Fact] void should_have_counted_the_delivery_in_the_rehearsal_before() => Context.HeldBeforeTheRedaction!.Received.ShouldEqual(2);
    [Fact] void should_no_longer_count_the_redacted_delivery_in_the_rehearsal() => Context.HeldAfterTheRedaction!.Received.ShouldEqual(1);
    [Fact] void should_keep_the_rehearsal_s_own_change() => Context.HeldAfterTheRedaction!.Note.ShouldEqual("held back");
    [Fact] void should_no_longer_count_the_redacted_delivery_in_production() => Context.HeldInProduction!.Received.ShouldEqual(1);
}
