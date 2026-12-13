// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_ending_a_branch_while_it_catches_up.given;

/// <summary>
/// A branch with a projection, appended to and ended right away, while its observers are still catching up and asking the
/// branch catalog for fork points.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleFixture"/>.</param>
public class a_branch_catching_up(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
{
    /// <summary>
    /// How long ending the branch may take. A call cycle between the catalog and the observers of the branch only broke
    /// on the 30-second response timeout.
    /// </summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    public IBranch Branch;
    public IBranch Ended;
    public TimeSpan Elapsed;
    public bool StorageRemains;

    public override bool AutoDiscoverArtifacts => false;
    public override IEnumerable<Type> EventTypes => [typeof(ProductPriced)];
    public override IEnumerable<Type> Projections => [typeof(ProductProjection)];

    /// <summary>
    /// End the branch, the way the specification is about.
    /// </summary>
    /// <param name="branch">The <see cref="IBranch"/> to end.</param>
    /// <returns>The <see cref="IBranch"/> after it ended.</returns>
    protected virtual Task<IBranch> End(IBranch branch) => branch.Discard();

    async Task Establish()
    {
        await EventStore.DiscoverAll();
        await EventStore.RegisterAll();
        (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
        await EventStore.Projections.GetHandlerFor<ProductProjection>().WaitTillActive();
        await EventStore.EventLog.Append($"product-{Guid.NewGuid():N}", new ProductPriced(10));
    }

    async Task Because()
    {
        Branch = await EventStore.EventLog.Branch("Simulation", $"run-{Guid.NewGuid():N}", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
        var simulation = await Branch.GetEventStore();
        await simulation.EventLog.Append($"product-{Guid.NewGuid():N}", new ProductPriced(20));

        var stopwatch = Stopwatch.StartNew();
        Ended = await End(Branch);
        Elapsed = stopwatch.Elapsed;

        StorageRemains = await Services.GetRequiredService<IStorage>()
            .GetEventStore(new Concepts.EventStoreName(EventStore.Name.Value))
            .NamespaceDataRemains(new Concepts.EventStoreNamespaceName(Branch.Namespace.Value));
    }
}
