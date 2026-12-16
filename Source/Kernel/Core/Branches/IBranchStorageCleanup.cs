// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines the cleanup of the branches of a namespace: deletes what a discarded or purged branch stored, away from the
/// <see cref="IBranchCatalog"/>.
/// </summary>
/// <remarks>
/// <para>
/// The grain is keyed by <see cref="BranchCatalogKey"/>, the same key as the catalog of the namespace. Removing a branch's
/// storage deactivates the branch's grains, and those may be waiting for the catalog - an observer catching up asks it for
/// fork points, an append asks whether the branch is writable. Removing inside a catalog turn would wait for them while they
/// wait for the catalog, so the catalog only records that a branch ended and leaves the removal to this grain.
/// </para>
/// <para>
/// A branch is never started again, so the storage of each one is removed once per activation, however many times it is asked for.
/// </para>
/// </remarks>
[Version(2)]
public interface IBranchStorageCleanup : IGrainWithStringKey
{
    /// <summary>
    /// Delete what an ended branch stored, and return when it is deleted.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> of the branch.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(BranchScope scope);

    /// <summary>
    /// Start deleting what an ended branch stored, without waiting for it.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> of the branch.</param>
    /// <returns>Awaitable task, completed as soon as the request is sent.</returns>
    [OneWay]
    Task StartRemoving(BranchScope scope);

    /// <summary>
    /// Preview or discard a rehearsal, removing its catalog entry only after cleanup succeeds.
    /// </summary>
    /// <param name="rehearsal">The rehearsal to discard.</param>
    /// <param name="dryRun">Whether to preview without deleting anything.</param>
    /// <returns>The storage targets.</returns>
    Task<RehearsalDiscardTargets> DiscardRehearsal(RehearsalName rehearsal, bool dryRun);
}
