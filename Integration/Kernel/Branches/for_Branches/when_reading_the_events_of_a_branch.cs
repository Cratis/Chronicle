// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_the_events_of_a_branch.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches;

/// <summary>
/// An event appended in a branch tells which branch it was appended in when it is read back through the branch. An
/// event of production the branch reads through to belongs to no branch, and neither does the branch's event once it
/// is merged into production.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class when_reading_the_events_of_a_branch(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string EventSourceId = $"product-{Guid.NewGuid():N}";
        public IBranch Branch;
        public AppendedEvent? OfProduction;
        public AppendedEvent? OfTheBranch;
        public AppendedEvent? Merged;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.EventLog.Append(EventSourceId, new PriceChanged(10));
        }

        async Task Because()
        {
            Branch = await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            var simulation = await Branch.GetEventStore();
            await simulation.EventLog.Append(EventSourceId, new PriceChanged(20));

            var read = await simulation.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, EventSourceId);
            OfProduction = read.Count > 0 ? read[0] : null;
            OfTheBranch = read.Count > 0 ? read[^1] : null;

            await Branch.Merge();
            var inProduction = await EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, EventSourceId);
            Merged = inProduction.Count > 0 ? inProduction[^1] : null;
        }
    }

    [Fact] void should_tell_the_name_of_the_branch_an_event_was_appended_in() => Context.OfTheBranch!.Context.Branch!.Name.ShouldEqual(Context.Branch.Name);
    [Fact] void should_tell_the_id_of_the_branch_an_event_was_appended_in() => Context.OfTheBranch!.Context.Branch!.Id.ShouldEqual(Context.Branch.Id);
    [Fact] void should_not_put_an_event_of_production_in_the_branch() => Context.OfProduction!.Context.Branch.ShouldBeNull();
    [Fact] void should_not_put_the_merged_event_in_the_branch() => Context.Merged!.Context.Branch.ShouldBeNull();
}
