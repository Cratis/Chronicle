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
    /// <returns>True for checkpoints that are idempotent and act only on the incarnation being removed.</returns>
    /// <remarks>
    /// While the namespace is closing nothing can admit the name again, so these checkpoints always act on the
    /// incarnation recorded with the operation. Forget and Cleanup keep requiring an operator.
    /// </remarks>
    public static bool IsReissuable(NamespaceRemovalStage stage) => stage is
        NamespaceRemovalStage.SettleReactions or
        NamespaceRemovalStage.Deactivate or
        NamespaceRemovalStage.Drop or
        NamespaceRemovalStage.VerifyDropped or
        NamespaceRemovalStage.DeleteListing;

    /// <summary>
    /// Gets whether a checkpoint may be issued again while an earlier issue of it might still be running.
    /// </summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>True for reissuable checkpoints whose effect only reads or requests, never deletes by name.</returns>
    /// <remarks>
    /// Drop and DeleteListing address storage by namespace name. A timed-out issue is not cancelled, so a late one
    /// could land after the removal completed and the name was admitted again, deleting the newer incarnation.
    /// Their timeout therefore requires an operator, while a reported failure or a crash may still reissue them.
    /// </remarks>
    public static bool MayOverlapAnUnfinishedIssue(NamespaceRemovalStage stage) =>
        IsReissuable(stage) && stage is not (NamespaceRemovalStage.Drop or NamespaceRemovalStage.DeleteListing);
}
