// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying.production.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_replaying;

/// <summary>
/// Production replays its projection, as it does after the projection's definition changed. Definitions are shared, so
/// a rehearsal and a branch of production rebuild their read models too, each from its own event log.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class production(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string Held = $"held-{Guid.NewGuid():N}";
        public string Untouched = $"untouched-{Guid.NewGuid():N}";
        public bool RehearsalHoldsItsOwnUntouched;
        public bool BranchHoldsItsOwnUntouched;
        public Stock? HeldInRehearsal;
        public Stock? HeldInBranch;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(StockReceived), typeof(StockNoted)];
        public override IEnumerable<Type> Projections => [typeof(StockProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Rebuilt");
            var projection = EventStore.Projections.GetHandlerFor<StockProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(Held, new StockReceived(1));
            var last = await EventStore.EventLog.Append(Untouched, new StockReceived(1));
            await projection.WaitTillReachesEventSequenceNumber(last.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<StockProjection>();
            var rehearsal = await EventStore.Branches.ForRehearsal("Rebuilt");
            var branch = await (await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)))).GetEventStore();
            var inRehearsal = new ScopedReplays(Services, rehearsal, production.Id.Value);
            var inBranch = new ScopedReplays(Services, branch, production.Id.Value);

            var noted = await rehearsal.EventLog.Append(Held, new StockNoted("rehearsed"));
            await rehearsal.Projections.GetHandlerFor<StockProjection>().WaitTillReachesEventSequenceNumber(noted.SequenceNumber);
            var branched = await branch.EventLog.Append(Held, new StockNoted("simulated"));
            await branch.Projections.GetHandlerFor<StockProjection>().WaitTillReachesEventSequenceNumber(branched.SequenceNumber);

            await EventStore.Projections.Replay<StockProjection>();
            await inRehearsal.WaitTillReplayed(() => inRehearsal.HoldsItsOwn(Untouched));
            await inBranch.WaitTillReplayed(() => inBranch.HoldsItsOwn(Untouched));
            RehearsalHoldsItsOwnUntouched = await inRehearsal.HoldsItsOwn(Untouched);
            BranchHoldsItsOwnUntouched = await inBranch.HoldsItsOwn(Untouched);
            HeldInRehearsal = await rehearsal.ReadModels.GetInstanceById<Stock>(Held);
            HeldInBranch = await branch.ReadModels.GetInstanceById<Stock>(Held);
        }
    }

    [Fact] void should_rebuild_the_rehearsal_s_read_model() => Context.RehearsalHoldsItsOwnUntouched.ShouldBeTrue();
    [Fact] void should_rebuild_the_branch_s_read_model() => Context.BranchHoldsItsOwnUntouched.ShouldBeTrue();
    [Fact] void should_keep_the_rehearsal_s_own_change() => Context.HeldInRehearsal!.Note.ShouldEqual("rehearsed");
    [Fact] void should_keep_the_branch_s_own_change() => Context.HeldInBranch!.Note.ShouldEqual("simulated");
    [Fact] void should_count_production_s_delivery_once_in_the_rehearsal() => Context.HeldInRehearsal!.Received.ShouldEqual(1);
    [Fact] void should_count_production_s_delivery_once_in_the_branch() => Context.HeldInBranch!.Received.ShouldEqual(1);
}
