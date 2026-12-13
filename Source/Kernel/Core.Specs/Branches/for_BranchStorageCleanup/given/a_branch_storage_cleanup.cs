// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Orleans.TestKit;

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.given;

public class a_branch_storage_cleanup : Specification
{
    protected static readonly BranchScope _branch = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    protected TestKitSilo _silo = new();
    protected IBranchStorageRemover _storageRemover;
    protected BranchStorageCleanup _cleanup;

    async Task Establish()
    {
        _storageRemover = Substitute.For<IBranchStorageRemover>();
        _silo.AddService(_storageRemover);
        _cleanup = await _silo.CreateGrainAsync<BranchStorageCleanup>(new BranchCatalogKey("shop", "tenant-a").ToString());
    }
}
