// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Coordinates one canonical namespace's creation and bounded removal from durable control state.</summary>
/// <param name="name">The canonical, validated namespace name.</param>
/// <param name="lifecycle">The control storage outside the namespace database.</param>
/// <param name="marker">The marker for this namespace, never a separate append-admission check.</param>
/// <param name="effects">The durable wake, creation, and removal effects.</param>
/// <param name="clock">The kernel clock.</param>
/// <param name="inFlight">Where the owner holds a removal checkpoint it left running between turns.</param>
/// <param name="eventStore">The event store owning the namespace.</param>
/// <param name="abandonedEffects">The silo's tracker for unfinished non-reissuable effects.</param>
/// <param name="logger">The logger for the failure behind a failed removal checkpoint.</param>
/// <param name="store">The event store storage used to check proposed physical locations.</param>
/// <param name="separateRecreatedNamespaceData">Whether to reserve new data locations on recreation.</param>
/// <remarks>
/// The owning grain must serialize Ensure, Remove, and recovery calls and refuse default-namespace removal before calling
/// this coordinator. Creation effects must not call back into an INamespaces grain awaiting Ensure. A lost effect reply
/// leaves Preparing intact, allowing the same reserved identity to be recovered, never replaced by a new identity.
/// </remarks>
public sealed partial class NamespaceIncarnationCoordinator(
    EventStoreNamespaceName name,
    INamespaceLifecycleStorage lifecycle,
    INamespaceMarkerStorage marker,
    INamespaceIncarnationEffects effects,
    TimeProvider clock,
    NamespaceRemovalInFlight? inFlight = null,
    EventStoreName? eventStore = null,
    NamespaceRemovalAbandonedEffects? abandonedEffects = null,
    ILogger? logger = null,
    IEventStoreStorage? store = null,
    bool separateRecreatedNamespaceData = false)
{
    INamespaceMarkerStorage? _refreshedMarker;
    NamespaceRemovalRecovery? _recovery;

    INamespaceMarkerStorage Marker => _refreshedMarker ?? marker;

    NamespaceRemovalRecovery Recovery => _recovery ??= new(
        lifecycle,
        async state =>
        {
            if (state.Stage != NamespaceRemovalStage.CloseMarker) return await effects.Remove(state);
            if (!await Marker.TryClose(state.Incarnation)) throw new NamespaceRecoveryRequired(state.Namespace);
            return NamespaceRemovalStageOutcome.Completed;
        },
        clock,
        inFlight,
        eventStore,
        abandonedEffects,
        logger);

    /// <summary>Releases a removed predecessor before reserving its replacement, then opens the namespace.</summary>
    /// <param name="listed">Whether an uninitialized legacy namespace is already listed; never overrides persisted intent.</param>
    /// <returns>The acknowledged open lifecycle with its stable identity.</returns>
    /// <exception cref="NamespaceClosing">Admission is closed by a pending removal.</exception>
    /// <exception cref="NamespaceRecoveryRequired">The lifecycle or marker requires reconciliation.</exception>
    /// <exception cref="NamespacePredecessorCachesNotReleased">Not all active silos acknowledged cache release, so no replacement was reserved.</exception>
    /// <exception cref="NamespaceLifecycleChanged">A conditional control write lost to another revision.</exception>
    public async Task<NamespaceLifecycle> Ensure(bool listed)
    {
        var current = await lifecycle.Get(name);
        if (current?.Status == NamespaceLifecycleStatus.Closing) throw new NamespaceClosing(current.Namespace);
        if (current?.Status == NamespaceLifecycleStatus.RecoveryRequired) throw new NamespaceRecoveryRequired(current.Namespace);
        if (current?.Status == NamespaceLifecycleStatus.Open) return await VerifyOpen(current);
        if (current is { Status: NamespaceLifecycleStatus.Removed }) await ReleasePredecessor(current);
        if (current is null || current.Status == NamespaceLifecycleStatus.Removed) current = await Reserve(current, listed);
        else await effects.EnsureWake(current.Revision);
        return await OpenPrepared(current);
    }

    /// <summary>Admits a legacy snapshot only if the namespace still has its first listed identity.</summary>
    /// <param name="listed">Whether the owner found an exact durable listing in this turn.</param>
    /// <returns>The acknowledged first incarnation.</returns>
    /// <exception cref="NamespaceCommitRejected">The legacy identity cannot be opened or adopted.</exception>
    public async Task<NamespaceLifecycle> OpenListedFirst(bool listed)
    {
        var current = await lifecycle.Get(name);
        if (current is not null) return AdoptListedFirst(current, listed);
        if (!listed) throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.Unavailable);

        try
        {
            return await OpenPrepared(await Reserve(null, listed: true));
        }
        catch (NamespaceLifecycleChanged)
        {
            throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
        }
        catch (NamespaceRecoveryRequired)
        {
            throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.Closing);
        }
    }

    /// <summary>Closes admission before driving one bounded removal attempt, preserving terminal outcomes.</summary>
    /// <param name="expected">The optional incarnation the caller means to remove, checked before anything is written.</param>
    /// <returns>The latest removal state; Closing and RecoveryRequired are not successful deletion.</returns>
    /// <exception cref="NamespaceIncarnationUnavailable">An expected incarnation was given and no lifecycle exists.</exception>
    /// <exception cref="NamespaceCommitRejected">The expected incarnation is not the current one.</exception>
    /// <exception cref="NamespaceLifecycleChanged">A conditional control write lost or the control state disappeared.</exception>
    public async Task<NamespaceLifecycle> Remove(NamespaceIncarnationId? expected = null)
    {
        var current = await lifecycle.Get(name);

        // Checked in the owner's turn and before anything is written or woken; the write below is a compare-and-swap on this read.
        if (expected is not null)
        {
            if (current is null) throw NamespaceIncarnationUnavailable.ForAbsentLifecycle(eventStore ?? string.Empty, name);
            if (current.Incarnation != expected) throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
        }
        if (current is null || current.Status == NamespaceLifecycleStatus.Preparing) current = await Ensure(true);
        if (current.Status is NamespaceLifecycleStatus.Removed or NamespaceLifecycleStatus.RecoveryRequired) return current;
        await effects.EnsureWake(current.Status == NamespaceLifecycleStatus.Open ? current.Revision + 1 : current.Revision);
        if (current.Status == NamespaceLifecycleStatus.Open)
        {
            // Notifications recorded before admission closed must have been reacted to before the drop, so a late
            // reaction cannot recreate the namespace's data afterwards.
            var reactionsSettleThrough = await effects.GetReactionsSettleThrough();
            var removal = current.BeginRemoval(Guid.NewGuid(), clock.GetUtcNow(), reactionsSettleThrough);
            if (separateRecreatedNamespaceData && BranchScope.TryParse(current.Namespace, out var scope))
            {
                var origin = await lifecycle.Get(scope.Namespace);
                removal = removal with { StorageName = NamespaceDataLocation.ResolveScope(scope, origin) };
            }
            await Save(current, removal);
        }
        return await Recovery.Tick(name) ?? throw new NamespaceLifecycleChanged(name);
    }

    NamespaceLifecycle AdoptListedFirst(NamespaceLifecycle current, bool listed) => current.Status switch
    {
        NamespaceLifecycleStatus.Closing or NamespaceLifecycleStatus.RecoveryRequired => throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.Closing),
        NamespaceLifecycleStatus.Open when current.PreviousIncarnation is null && listed &&
            string.Equals(current.Namespace.Value, name.Value, StringComparison.Ordinal) => current,
        _ => throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch)
    };

    async Task ReleasePredecessor(NamespaceLifecycle removed)
    {
        await effects.ForgetPredecessor(removed);

        // The release can dispose the namespace database handle held by the original marker.
        if (store is IHaveNamespaceIncarnations capability) _refreshedMarker = capability.GetNamespaceMarker(removed.Namespace);
    }

    async Task<NamespaceLifecycle> OpenPrepared(NamespaceLifecycle current)
    {
        if (!await Marker.TryOpen(current.Incarnation, current.PreviousIncarnation))
        {
            await Save(current, current.RequireRecovery("NamespaceMarkerOpenNotAcknowledged"));
            throw new NamespaceRecoveryRequired(current.Namespace);
        }
        if (current.NotifyOnOpen) await effects.Create(current);
        return await Save(current, current with { Revision = current.Revision + 1, Status = NamespaceLifecycleStatus.Open, NotifyOnOpen = false });
    }

    async Task<NamespaceLifecycle> Reserve(NamespaceLifecycle? previous, bool listed)
    {
        var canonical = previous?.Namespace ?? name;
        var dataGeneration = previous?.DataGeneration ?? 0;
        string? storageName = null;
        if (separateRecreatedNamespaceData && previous?.Status == NamespaceLifecycleStatus.Removed &&
            !BranchScope.TryParse(canonical, out _) && lifecycle.SeparatesRecreatedData && store is not null &&
            await store.ReserveRecreatedNamespaceData(canonical, dataGeneration) is { } reservation)
        {
            (storageName, dataGeneration) = reservation;
        }

        var prepared = new NamespaceLifecycle(canonical, NamespaceIncarnationId.New(), clock.GetUtcNow())
        {
            Revision = (previous?.Revision ?? 0) + 1,
            DataGeneration = dataGeneration,
            StorageName = storageName,
            PreviousIncarnation = previous?.Incarnation,
            NotifyOnOpen = previous is not null || !listed
        };
        await effects.EnsureWake(prepared.Revision);
        if (!await lifecycle.TryWrite(name, previous?.Revision, prepared)) throw new NamespaceLifecycleChanged(name);
        return prepared;
    }

    async Task<NamespaceLifecycle> VerifyOpen(NamespaceLifecycle current)
    {
        var installed = await Marker.Get();
        if (installed is { IsOpen: true } && installed.Incarnation == current.Incarnation) return current;
        await Save(current, current.RequireRecovery("NamespaceOpenMarkerMismatch"));
        throw new NamespaceRecoveryRequired(current.Namespace);
    }

    async Task<NamespaceLifecycle> Save(NamespaceLifecycle previous, NamespaceLifecycle next) =>
        await lifecycle.TryWrite(name, previous.Revision, next) ? next : throw new NamespaceLifecycleChanged(name);
}
