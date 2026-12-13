// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model.and_the_branch_changed_it.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;

/// <summary>
/// A branch changing a read model writes its own container and nothing else: no container suffixed for it twice, and no
/// tombstones for containers of other scopes.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_branch_changed_it(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string ProductId = $"product-{Guid.NewGuid():N}";
        public string Suffix = string.Empty;
        public Product? InBranch;
        public IEnumerable<string> ReadModelContainers = [];
        public IEnumerable<string> TombstonedContainers = [];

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
            var placed = await EventStore.EventLog.Append(ProductId, new ProductPriced(10));
            await projection.WaitTillReachesEventSequenceNumber(placed.SequenceNumber);
        }

        async Task Because()
        {
            var branch = await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            Suffix = branch.Namespace.Value[(branch.Namespace.Value.LastIndexOf('~') + 1)..];
            var simulation = await branch.GetEventStore();

            var inBranch = await simulation.EventLog.Append(ProductId, new ProductPriced(20));
            await simulation.Projections.GetHandlerFor<ProductProjection>().WaitTillReachesEventSequenceNumber(inBranch.SequenceNumber);
            InBranch = await simulation.ReadModels.GetInstanceById<Product>(ProductId);

            var setup = (IChronicleSetupFixture)this;
            ReadModelContainers = await (await setup.ReadModelsDatabase.Database.ListCollectionNamesAsync()).ToListAsync();
            var tombstones = setup.EventStoreForNamespaceDatabase.Database.GetCollection<BsonDocument>($"branch-tombstones~{Suffix}");
            TombstonedContainers = (await tombstones.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync()).Select(_ => _["container"].AsString).ToArray();
        }
    }

    [Fact] void should_apply_the_branch_s_change() => Context.InBranch!.Price.ShouldEqual(20m);
    [Fact] void should_keep_the_change_in_the_branch_s_own_container() => Context.ReadModelContainers.Any(_ => _.EndsWith($"~{Context.Suffix}", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_create_a_container_suffixed_twice() => Context.ReadModelContainers.Any(_ => _.EndsWith($"~{Context.Suffix}~{Context.Suffix}", StringComparison.Ordinal)).ShouldBeFalse();
    [Fact] void should_keep_no_tombstones_for_containers_of_other_scopes() => Context.TombstonedContainers.Any(_ => _.Contains('~')).ShouldBeFalse();
}
