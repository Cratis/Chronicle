// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines the branch catalog of a namespace: registers rehearsals, starts branches and moves them through their lease.
/// </summary>
/// <remarks>
/// The grain is keyed by <see cref="BranchCatalogKey"/>. It serializes every change to the catalog of its namespace,
/// so two callers starting the same branch cannot both succeed, and records every lifecycle transition as a system
/// event before the catalog entry is saved.
/// </remarks>
[Version(3)]
public interface IBranchCatalog : IGrainWithStringKey
{
    /// <summary>
    /// Register a rehearsal declared by the application, or change its merge setting.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <param name="allowMerge">Whether the rehearsal may be merged into main.</param>
    /// <returns>The catalog entry of the rehearsal.</returns>
    Task<BranchDescriptor> RegisterRehearsal(RehearsalName rehearsal, bool allowMerge);

    /// <summary>
    /// Check that the rehearsal can be discarded and, unless previewing, reserve its catalog until cleanup finishes.
    /// </summary>
    /// <param name="rehearsal">The rehearsal to discard.</param>
    /// <param name="dryRun">Whether to preview without reserving.</param>
    /// <returns>The other branch and rehearsal entries used to check for collisions.</returns>
    Task<BranchDescriptor[]> PrepareDiscardRehearsal(RehearsalName rehearsal, bool dryRun);

    /// <summary>Admits an observer start only while the rehearsal is registered and not reserved for discard.</summary>
    /// <param name="rehearsal">The observed rehearsal.</param>
    /// <param name="admission">The identifier of the admission to release after the start.</param>
    /// <returns>True if the observer may start.</returns>
    Task<bool> TryAdmitRehearsalObserver(RehearsalName rehearsal, Guid admission);

    /// <summary>Releases an observer start previously admitted by the catalog.</summary>
    /// <param name="admission">The admission identifier.</param>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRehearsalObserver(Guid admission);

    /// <summary>
    /// Release the discard reservation, recording the discard and deleting the entry only if cleanup succeeded.
    /// </summary>
    /// <param name="rehearsal">The rehearsal to discard.</param>
    /// <param name="storageRemoved">Whether cleanup succeeded.</param>
    /// <returns>Awaitable task.</returns>
    Task DiscardRehearsal(RehearsalName rehearsal, bool storageRemoved);

    /// <summary>
    /// Start a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/> supplied by the application.</param>
    /// <param name="origin">The <see cref="BranchOrigin"/>: main or a registered rehearsal.</param>
    /// <param name="tags">The tags to give the branch.</param>
    /// <param name="lease">The required <see cref="BranchLease"/>.</param>
    /// <returns>The catalog entry of the branch.</returns>
    Task<BranchDescriptor> Start(BranchName name, BranchId id, BranchOrigin origin, IEnumerable<string> tags, BranchLease lease);

    /// <summary>
    /// Get a rehearsal or branch, with its status brought up to date.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The catalog entry, or <see langword="null"/> if there is none.</returns>
    Task<BranchDescriptor?> Get(BranchName name, BranchId id);

    /// <summary>
    /// Get the open rehearsals and branches with a name, with their status brought up to date.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <returns>The open catalog entries with the name.</returns>
    Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name);

    /// <summary>
    /// Ensure a rehearsal or branch can be appended to, before an append.
    /// </summary>
    /// <remarks>
    /// A rehearsal is declared by the application, so its first use registers it when it is not registered yet - which is
    /// how a merged rehearsal comes back, fresh and empty. A branch must be open and writable, and the append counts as
    /// activity that renews its lease.
    /// </remarks>
    /// <param name="scope">The <see cref="BranchScope"/> appended to.</param>
    /// <returns>The catalog entry of the rehearsal or branch.</returns>
    /// <exception cref="BranchNotFoundForScope">No open branch matches the scope.</exception>
    /// <exception cref="BranchIsReadOnly">The branch has expired or the scope is being merged.</exception>
    Task<BranchDescriptor> EnsureWritable(BranchScope scope);

    /// <summary>
    /// Ensure a sequence can append to a rehearsal or branch and record its admission so a merge can drain it.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> appended to.</param>
    /// <param name="sequenceId">The sequence appending to the scope.</param>
    /// <returns>The catalog entry of the rehearsal or branch.</returns>
    /// <exception cref="BranchIsMerging">The scope has a write fence.</exception>
    Task<BranchDescriptor> EnsureWritable(BranchScope scope, EventSequenceId sequenceId);

    /// <summary>
    /// Find the open rehearsal or branch a scope addresses.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/>.</param>
    /// <returns>The up to date catalog entry, or null when nothing open matches.</returns>
    Task<BranchDescriptor?> Find(BranchScope scope);

    /// <summary>
    /// Get the fork points of the open branches that see an origin: the branches of main, or of a rehearsal, and for main
    /// also the branches of every rehearsal, which see main where the rehearsal has not changed an instance.
    /// </summary>
    /// <param name="origin">The <see cref="BranchOrigin"/> about to change an instance.</param>
    /// <returns>The <see cref="BranchForkPoint">fork points</see>, ordered by fork point.</returns>
    /// <remarks>
    /// Answered from memory, without advancing any lease. Every branch started before the call returned is included.
    /// </remarks>
    Task<IEnumerable<BranchForkPoint>> GetForkPoints(BranchOrigin origin);

    /// <summary>
    /// Record that a rehearsal or branch was merged, which ends it. A merged rehearsal comes back fresh and empty on its
    /// next use.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> of the rehearsal or branch.</param>
    /// <param name="mergedEvents">How many events were merged.</param>
    /// <returns>The catalog entry after the merge.</returns>
    /// <exception cref="BranchNotFoundForScope">Nothing open matches the scope.</exception>
    /// <exception cref="RehearsalMergeNotAllowed">The rehearsal was not registered to allow merging.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has ended.</exception>
    Task<BranchDescriptor> RecordMerge(BranchScope scope, int mergedEvents);

    /// <summary>
    /// Fence writes to the source of a merge and get the sequences already admitted to write.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
    /// <returns>The fence token and the known writers.</returns>
    /// <exception cref="BranchIsMerging">Another merge already holds the fence.</exception>
    Task<BranchMergeFence> BeginMerge(BranchScope scope);

    /// <summary>
    /// Release a write fence if its token is still current.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
    /// <param name="fence">The token returned when the fence was acquired.</param>
    /// <returns>Awaitable task.</returns>
    Task ReleaseMerge(BranchScope scope, Guid fence);

    /// <summary>
    /// Record a merge only if its write fence is current, leaving the fence held through storage cleanup.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
    /// <param name="mergedEvents">How many events were merged.</param>
    /// <param name="fence">The token returned when the fence was acquired.</param>
    /// <returns>The catalog entry after the merge.</returns>
    /// <exception cref="BranchMergeFenceLost">The write fence is no longer current.</exception>
    Task<BranchDescriptor> RecordMerge(BranchScope scope, int mergedEvents, Guid fence);

    /// <summary>
    /// Renew the lease of a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The catalog entry after the renewal.</returns>
    Task<BranchDescriptor> Renew(BranchName name, BranchId id);

    /// <summary>
    /// Discard a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The catalog entry after the branch was discarded.</returns>
    Task<BranchDescriptor> Discard(BranchName name, BranchId id);

    /// <summary>
    /// Bring every open branch up to date with its lease.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Sweep();
}
