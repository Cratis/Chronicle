// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.given;

public class a_branch_storage_cleanup : Specification
{
    protected static readonly BranchScope _branch = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    protected static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");
    protected TestKitSilo _silo = new();
    protected IBranchStorageRemover _storageRemover;
    protected BranchStorageCleanup _cleanup;
    protected IBranchCatalogStorage _catalog;

    async Task Establish()
    {
        _storageRemover = Substitute.For<IBranchStorageRemover>();
        _catalog = new Storage.InMemory.Branches.BranchCatalogStorage();
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("shop").GetNamespace("tenant-a").Branches.Returns(_catalog);
        _silo.AddService(storage);
        _silo.AddService<ILogger<BranchStorageCleanup>>(NullLogger<BranchStorageCleanup>.Instance);
        _silo.AddService(_storageRemover);
        _cleanup = await _silo.CreateGrainAsync<BranchStorageCleanup>(new BranchCatalogKey("shop", "tenant-a").ToString());
    }

    protected Task MarkBranchPendingRemoval() => _catalog.Save(BranchDescriptor.ForBranch(
        "Simulation", "run-1", BranchOrigin.Main, 0UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UnixEpoch)
        with { Status = BranchStatus.Discarded, StorageRemovalPending = true });
}
