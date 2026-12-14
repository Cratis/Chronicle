// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Executes individual cleanup checkpoints after the lifecycle owner has persisted their intent and closed the marker.
/// This is an internal orchestration seam, not a public removal endpoint or an admission check.
/// </summary>
public interface INamespaceRemovalSteps
{
    /// <summary>Executes exactly one Forget, Cleanup, Drop, or DeleteListing checkpoint.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The canonical namespace.</param>
    /// <param name="stage">The persisted removal checkpoint.</param>
    /// <returns>The acknowledged checkpoint completion; exceptions do not prove the provider's terminal outcome.</returns>
    Task Execute(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceRemovalStage stage);

    /// <summary>
    /// Executes the lifecycle's current Cleanup, SettleReactions, Deactivate, Drop, VerifyDropped or DeleteListing
    /// checkpoint within its persisted attempt deadline.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="state">The issued lifecycle intent, carrying the checkpoint and the attempt deadline.</param>
    /// <param name="progressed">Called as Cleanup handles each observer or reminder.</param>
    /// <returns>The acknowledged outcome of the checkpoint; exceptions do not prove the provider's terminal outcome.</returns>
    /// <remarks>
    /// The lifecycle owner can track Cleanup across turns so the observers it waits for can call the owner. Other
    /// checkpoints do not wait for namespace grains inside the owner's turn. Best-effort work inside a checkpoint,
    /// such as releasing grains, only spends part of the time left before the deadline.
    /// </remarks>
    Task<NamespaceRemovalStageOutcome> ExecuteForIncarnation(EventStoreName eventStore, NamespaceLifecycle state, Action? progressed = null);

    /// <summary>Checks storage for the terminal outcome of an outstanding Cleanup, Drop or DeleteListing without repeating it.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="state">The outstanding lifecycle intent.</param>
    /// <returns>Whether the expected terminal outcome is present in storage.</returns>
    Task<bool> OutcomeReached(EventStoreName eventStore, NamespaceLifecycle state);

    /// <summary>Forgets cached casing and requests grain release after recording a verified listing deletion.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="state">The acknowledged tombstone.</param>
    /// <returns>The release request, not the grains' deactivation acknowledgements.</returns>
    Task ReleaseReconciledListing(EventStoreName eventStore, NamespaceLifecycle state);

    /// <summary>Gets the position up to which the reactions to namespace notifications must have run before removal drops the namespace.</summary>
    /// <returns>The system event sequence's tail, or null when it holds no event.</returns>
    Task<EventSequenceNumber?> GetReactionsSettleThrough();

    /// <summary>Performs the opt-in Forget checkpoint with its exact persisted operation identity.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="state">The issued lifecycle intent.</param>
    /// <returns>The acknowledged callback and any required legacy observer cleanup.</returns>
    Task ForgetForIncarnation(EventStoreName eventStore, NamespaceLifecycle state);
}
