// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip.and_merging_a_rehearsal.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;

/// <summary>
/// A rehearsal registered to allow merging keeps its appends away from production until it is merged, and merging it
/// deletes it, so its next use starts empty.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_merging_a_rehearsal(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public ulong ProductionCountBeforeMerge;
        public ulong ProductionCountAfterMerge;
        public ulong RehearsalTailAfterMerge;
        public string Product = $"product-{Guid.NewGuid():N}";

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Staging", allowMerge: true);
        }

        async Task Because()
        {
            var staging = await EventStore.Branches.ForRehearsal("Staging");
            await staging.EventLog.Append(Product, new PriceChanged(20));
            await staging.EventLog.Append(Product, new PriceChanged(30));

            var setup = (IChronicleSetupFixture)this;
            ProductionCountBeforeMerge = (await setup.GetEventLogStorage().GetCount()).Value;

            await EventStore.Branches.MergeRehearsal("Staging");

            ProductionCountAfterMerge = (await setup.GetEventLogStorage().GetCount()).Value;
            RehearsalTailAfterMerge = (await setup.GetEventLogStorage($"{EventStore.Namespace}~staging").GetTailSequenceNumber()).Value;
        }
    }

    [Fact] void should_append_both_rehearsal_events_to_production_when_merged() => Context.ProductionCountAfterMerge.ShouldEqual(Context.ProductionCountBeforeMerge + 2);
    [Fact] void should_delete_the_rehearsal_events() => Context.RehearsalTailAfterMerge.ShouldEqual(ulong.MaxValue);
}
