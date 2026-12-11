// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_SnapshotBranches.given;

/// <summary>
/// The branch catalog of tenant-a in the event store shop has one branch of main, forked at <see cref="ForkPoint"/>.
/// </summary>
public class snapshot_branches : Specification
{
    protected const ulong ForkPoint = 10UL;
    protected static readonly BranchForkPoint _branch = new(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "what-if"), ForkPoint, false);
    protected IGrainFactory _grainFactory;
    protected IBranchCatalog _catalog;
    protected SnapshotBranches _snapshots;

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _catalog = Substitute.For<IBranchCatalog>();
        _grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey("shop", "tenant-a").ToString(), null).Returns(_catalog);
        _catalog.GetForkPoints(BranchOrigin.Main).Returns([_branch]);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IGrainFactory)).Returns(_grainFactory);
        _snapshots = new(services);
    }
}
