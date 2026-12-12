// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying.a_branch.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying;

/// <summary>
/// A branch changed one product and left another alone, while main changed both after the fork. Replaying the branch's
/// projection rebuilds its read model from main's events up to the fork point and its own events after it: main's later
/// changes stay out.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class a_branch(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Changed = $"changed-{Guid.NewGuid():N}";
        public string Left = $"left-{Guid.NewGuid():N}";
        public Product? ChangedReplayed;
        public Product? LeftReplayed;
        public Product? LeftInMain;
        public bool HoldsItsOwnLeftAfterTheReplay;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(ProductPriced)];
        public override IEnumerable<Type> Projections => [typeof(ProductProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            var projection = EventStore.Projections.GetHandlerFor<ProductProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(Changed, new ProductPriced(10));
            var placed = await EventStore.EventLog.Append(Left, new ProductPriced(5));
            await projection.WaitTillReachesEventSequenceNumber(placed.SequenceNumber);
        }

        async Task Because()
        {
            var branch = await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            var simulation = await branch.GetEventStore();
            var projection = EventStore.Projections.GetHandlerFor<ProductProjection>();
            var replays = new ScopedReplays(Services, simulation, projection.Id.Value);

            await EventStore.EventLog.Append(Changed, new ProductPriced(99));
            var changedInMain = await EventStore.EventLog.Append(Left, new ProductPriced(50));
            await projection.WaitTillReachesEventSequenceNumber(changedInMain.SequenceNumber);
            var inBranch = await simulation.EventLog.Append(Changed, new ProductPriced(20));
            await simulation.Projections.GetHandlerFor<ProductProjection>().WaitTillReachesEventSequenceNumber(inBranch.SequenceNumber);

            await replays.Replay();
            await replays.WaitTillReplayed(() => replays.HoldsItsOwn(Left));
            HoldsItsOwnLeftAfterTheReplay = await replays.HoldsItsOwn(Left);
            ChangedReplayed = await simulation.ReadModels.GetInstanceById<Product>(Changed);
            LeftReplayed = await simulation.ReadModels.GetInstanceById<Product>(Left);
            LeftInMain = await EventStore.ReadModels.GetInstanceById<Product>(Left);
        }
    }

    [Fact] void should_rebuild_every_product_it_sees_in_its_own_read_model() => Context.HoldsItsOwnLeftAfterTheReplay.ShouldBeTrue();
    [Fact] void should_rebuild_its_own_change() => Context.ChangedReplayed!.Price.ShouldEqual(20m);
    [Fact] void should_rebuild_the_product_it_left_as_it_was_at_the_fork_point() => Context.LeftReplayed!.Price.ShouldEqual(5m);
    [Fact] void should_leave_main_as_it_is() => Context.LeftInMain!.Price.ShouldEqual(50m);
}
