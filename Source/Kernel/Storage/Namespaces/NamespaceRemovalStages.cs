// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>
/// The order of the <see cref="NamespaceRemovalStage"/> checkpoints, and what may be done again after an unknown outcome.
/// </summary>
public static class NamespaceRemovalStages
{
    /// <summary>Gets the checkpoint that follows an acknowledged one.</summary>
    /// <param name="stage">The acknowledged checkpoint.</param>
    /// <returns>The next checkpoint, <see cref="NamespaceRemovalStage.Complete"/> after the last.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The checkpoint has no successor.</exception>
    public static NamespaceRemovalStage Next(NamespaceRemovalStage stage) => stage switch
    {
        NamespaceRemovalStage.CloseMarker => NamespaceRemovalStage.Forget,
        NamespaceRemovalStage.Forget => NamespaceRemovalStage.Cleanup,
        NamespaceRemovalStage.Cleanup => NamespaceRemovalStage.SettleReactions,
        NamespaceRemovalStage.SettleReactions => NamespaceRemovalStage.Deactivate,
        NamespaceRemovalStage.Deactivate => NamespaceRemovalStage.Drop,
        NamespaceRemovalStage.Drop => NamespaceRemovalStage.VerifyDropped,
        NamespaceRemovalStage.VerifyDropped => NamespaceRemovalStage.DeleteListing,
        NamespaceRemovalStage.DeleteListing => NamespaceRemovalStage.Complete,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "The checkpoint has no successor.")
    };

    /// <summary>Gets whether a checkpoint's effect changes or deletes namespace state.</summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>True from <see cref="NamespaceRemovalStage.Forget"/> until completion.</returns>
    public static bool IsDestructive(NamespaceRemovalStage stage) =>
        stage is not (NamespaceRemovalStage.None or NamespaceRemovalStage.CloseMarker or NamespaceRemovalStage.Complete);

    /// <summary>
    /// Gets whether a checkpoint may be issued again automatically when the outcome of an earlier issue is unknown.
    /// </summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>True for checkpoints that only read or request, and act only on the incarnation being removed.</returns>
    /// <remarks>
    /// Drop and DeleteListing address storage by namespace name. An earlier issue whose outcome is unknown may still
    /// be running, and could land after a reissue completed the removal and the name was admitted again, deleting the
    /// newer incarnation. They keep requiring an operator, as do Forget and Cleanup. An operator can reconcile
    /// Cleanup before resuming it.
    /// </remarks>
    public static bool IsReissuable(NamespaceRemovalStage stage) => stage is
        NamespaceRemovalStage.SettleReactions or
        NamespaceRemovalStage.Deactivate or
        NamespaceRemovalStage.VerifyDropped;

    /// <summary>Gets whether the outcome of the checkpoint can be verified from storage without reissuing it.</summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>True for Cleanup, Drop or DeleteListing.</returns>
    public static bool IsReconcilable(NamespaceRemovalStage stage) => stage is
        NamespaceRemovalStage.Cleanup or NamespaceRemovalStage.Drop or NamespaceRemovalStage.DeleteListing;

    /// <summary>Gets whether an operator may resume an unfinished checkpoint after reconciliation.</summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>True for Cleanup once the earlier issue is no longer running.</returns>
    /// <remarks>Cleanup only removes the closing name's observers, and the name cannot be admitted before removal completes.</remarks>
    public static bool IsRepeatableAfterReconciliation(NamespaceRemovalStage stage) => stage is NamespaceRemovalStage.Cleanup;

    /// <summary>Checks whether the persisted lifecycle still authorizes the issued drop.</summary>
    /// <param name="current">The current persisted lifecycle.</param>
    /// <param name="issued">The checkpoint that issued the drop.</param>
    /// <returns>Whether the exact issuing checkpoint is still current.</returns>
    internal static bool IsIssuingDrop(NamespaceLifecycle? current, NamespaceLifecycle issued) =>
        current is { Status: NamespaceLifecycleStatus.Closing, Stage: NamespaceRemovalStage.Drop, DestructiveAttemptOutstanding: true } &&
        (current.Namespace.Value, current.Revision, current.Incarnation, current.OperationId) ==
        (issued.Namespace.Value, issued.Revision, issued.Incarnation, issued.OperationId);
}
