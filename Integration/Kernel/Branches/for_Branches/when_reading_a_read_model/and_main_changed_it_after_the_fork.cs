// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model.and_main_changed_it_after_the_fork.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;

/// <summary>
/// A branch sees production's read models as they were when it was started: production moving on afterwards does not
/// change what the branch reads, and what the branch appends does not change production.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_main_changed_it_after_the_fork(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string ProductId = $"product-{Guid.NewGuid():N}";
        public Product? InBranchAfterMainChanged;
        public Product? InMainAfterMainChanged;
        public Product? InBranchAfterBranchChanged;
        public Product? InMainAfterBranchChanged;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];
        public override IEnumerable<Type> Projections => [typeof(ProductProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            var projection = EventStore.Projections.GetHandlerFor<ProductProjection>();
            await projection.WaitTillActive();
            var placed = await EventStore.EventLog.Append(ProductId, new PriceChanged(10));
            await projection.WaitTillReachesEventSequenceNumber(placed.SequenceNumber);
        }

        async Task Because()
        {
            var branch = await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            var simulation = await branch.GetEventStore();
            var projection = EventStore.Projections.GetHandlerFor<ProductProjection>();

            var changed = await EventStore.EventLog.Append(ProductId, new PriceChanged(99));
            await projection.WaitTillReachesEventSequenceNumber(changed.SequenceNumber);
            InMainAfterMainChanged = await EventStore.ReadModels.GetInstanceById<Product>(ProductId);
            InBranchAfterMainChanged = await simulation.ReadModels.GetInstanceById<Product>(ProductId);

            var inBranch = await simulation.EventLog.Append(ProductId, new PriceChanged(20));
            await simulation.Projections.GetHandlerFor<ProductProjection>().WaitTillReachesEventSequenceNumber(inBranch.SequenceNumber);
            InBranchAfterBranchChanged = await simulation.ReadModels.GetInstanceById<Product>(ProductId);
            InMainAfterBranchChanged = await EventStore.ReadModels.GetInstanceById<Product>(ProductId);
        }
    }

    [Fact] void should_change_production() => Context.InMainAfterMainChanged!.Price.ShouldEqual(99m);
    [Fact] void should_keep_the_branch_at_the_fork_point() => Context.InBranchAfterMainChanged!.Price.ShouldEqual(10m);
    [Fact] void should_apply_the_branch_s_own_change_in_the_branch() => Context.InBranchAfterBranchChanged!.Price.ShouldEqual(20m);
    [Fact] void should_keep_the_branch_s_change_away_from_production() => Context.InMainAfterBranchChanged!.Price.ShouldEqual(99m);
}
