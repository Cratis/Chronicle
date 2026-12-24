// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip.and_merging_the_branch.context;
using KernelBranchProvenance = Cratis.Chronicle.Concepts.Branches.BranchProvenance;
using KernelEventStoreNamespaceName = Cratis.Chronicle.Concepts.EventStoreNamespaceName;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;

/// <summary>
/// A branch started from the event log takes appends of its own, numbered after its fork point and kept away from
/// production, and merging it appends them to production with a reference to where they came from.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_merging_the_branch(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public IBranch Branch;
        public IBranch Merged;
        public ulong ForkPoint;
        public ulong BranchSequenceNumber;
        public ulong ProductionCountBeforeBranchAppend;
        public ulong ProductionCountBeforeMerge;
        public ulong ProductionCountAfterMerge;
        public KernelEventStoreNamespaceName? MergedFrom;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.EventLog.Append("product-1", new PriceChanged(10));
        }

        async Task Because()
        {
            var id = $"run-{Guid.NewGuid():N}";
            Branch = await EventStore.EventLog.Branch("Simulation", id, new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            ForkPoint = Branch.ForkPoint.Value;

            var setup = (IChronicleSetupFixture)this;
            ProductionCountBeforeBranchAppend = (await setup.GetEventLogStorage().GetCount()).Value;

            var simulation = await Branch.GetEventStore();
            var appended = await simulation.EventLog.Append("product-1", new PriceChanged(20));
            BranchSequenceNumber = appended.SequenceNumber.Value;

            ProductionCountBeforeMerge = (await setup.GetEventLogStorage().GetCount()).Value;

            Merged = await Branch.Merge();

            ProductionCountAfterMerge = (await setup.GetEventLogStorage().GetCount()).Value;
            var tail = await setup.GetEventLogStorage().GetTailSequenceNumber();
            var merged = await setup.GetEventLogStorage().GetEventAt(tail);
            MergedFrom = KernelBranchProvenance.MergedFrom(merged.Context.Causation);
        }
    }

    [Fact] void should_number_the_branch_event_after_the_fork_point() => Context.BranchSequenceNumber.ShouldEqual(Context.ForkPoint + 1);
    [Fact] void should_keep_the_branch_event_away_from_production() => Context.ProductionCountBeforeMerge.ShouldEqual(Context.ProductionCountBeforeBranchAppend);
    [Fact] void should_append_the_branch_event_to_production_when_merged() => Context.ProductionCountAfterMerge.ShouldEqual(Context.ProductionCountBeforeMerge + 1);
    [Fact] void should_record_where_the_merged_event_came_from() => Context.MergedFrom!.Value.ShouldEqual(Context.Branch.Namespace.Value);
    [Fact] void should_end_the_branch() => Context.Merged.Status.ShouldEqual(BranchStatus.Merged);
}
