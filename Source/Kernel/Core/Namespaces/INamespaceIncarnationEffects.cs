// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Defines the durable owner's effects, separate from namespace admission.</summary>
public interface INamespaceIncarnationEffects
{
    /// <summary>Installs the durable recovery reminder before pending control state is committed.</summary>
    /// <param name="revision">The pending control revision this wake must protect until terminal proof covers it.</param>
    /// <returns>The durable reminder acknowledgement.</returns>
    Task EnsureWake(long revision);

    /// <summary>Requires every active silo to evict the predecessor namespace's encryption keys and grain state admission.</summary>
    /// <param name="state">The removed predecessor, before any replacement is reserved.</param>
    /// <returns>A task that completes once every active silo has acknowledged the cache release.</returns>
    /// <exception cref="NamespacePredecessorCachesNotReleased">Not all active silos acknowledged the cache release.</exception>
    Task ForgetPredecessor(NamespaceLifecycle state);

    /// <summary>Records the creation notification, then commits the namespace listing and publishes its notification.</summary>
    /// <param name="state">The reserved identity; repeated notifications must be safe after a lost acknowledgement.</param>
    /// <returns>The acknowledged creation effects.</returns>
    Task Create(NamespaceLifecycle state);

    /// <summary>Executes one already-recorded destructive checkpoint, never marker close.</summary>
    /// <param name="state">The persisted removal intent.</param>
    /// <returns>The acknowledged outcome of the checkpoint.</returns>
    Task<NamespaceRemovalStageOutcome> Remove(NamespaceLifecycle state);

    /// <summary>Checks storage for a terminal outcome without issuing the outstanding effect.</summary>
    /// <param name="state">The persisted removal intent.</param>
    /// <returns>Whether storage verifies the outcome of the effect.</returns>
    Task<bool> OutcomeReached(NamespaceLifecycle state);

    /// <summary>
    /// Releases node-local storage caches after recording a verified drop.
    /// </summary>
    /// <param name="state">The acknowledged lifecycle checkpoint.</param>
    /// <returns>The cache release acknowledgement.</returns>
    Task ReleaseReconciledDrop(NamespaceLifecycle state);

    /// <summary>Releases cached state and requests grain release for the reconciled listing.</summary>
    /// <param name="state">The acknowledged tombstone.</param>
    /// <returns>The release request, not the grains' deactivation acknowledgements.</returns>
    Task ReleaseReconciledListing(NamespaceLifecycle state);

    /// <summary>Gets the position up to which the reactions to namespace notifications must have run before the drop.</summary>
    /// <returns>The system event sequence's tail, or null when it holds no event.</returns>
    Task<EventSequenceNumber?> GetReactionsSettleThrough();
}
