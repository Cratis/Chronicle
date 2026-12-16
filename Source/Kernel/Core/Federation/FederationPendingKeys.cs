// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Serializes requests for and installation of the pending federation key across silos.
/// </summary>
/// <param name="state">The deletable pending key state.</param>
/// <param name="registry">The registry of installed identities.</param>
/// <param name="timeProvider">The lease clock.</param>
public sealed class FederationPendingKeys(
    [PersistentState(nameof(FederationPendingKeyState), WellKnownGrainStorageProviders.FederationPendingKeys)] IPersistentState<FederationPendingKeyState> state,
    IFederationCertificateRegistry registry,
    TimeProvider timeProvider) : Grain, IFederationPendingKeys
{
    /// <summary>
    /// Limits how long a failed or disconnected operation can hold the slot.
    /// </summary>
    internal static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);

    /// <inheritdoc/>
    public async Task<FederationPendingKeyAcquisition> Acquire(string reason, DateTimeOffset notBefore, string? identitySerial, string operationId)
    {
        var installedSerial = (await registry.GetInstalledIdentity())?.Serial;
        await DiscardForOldIdentity(installedSerial);
        if (installedSerial != identitySerial)
        {
            return new(false, null);
        }

        if (!state.RecordExists)
        {
            return new(true, null);
        }

        var pending = state.State;
        if (IsLive(pending))
        {
            return new(false, pending.OperationId == operationId ? pending : null);
        }

        if (pending.Reason != reason || pending.StagedAt < notBefore)
        {
            await state.ClearStateAsync();
            return new(true, null);
        }

        return new(false, await Save(Lease(pending, operationId)));
    }

    /// <inheritdoc/>
    public async Task<FederationPendingKeyState?> Stage(FederationPendingKeyState pending, string operationId)
    {
        var installed = await registry.GetInstalledIdentity();
        var alreadyStagedForIdentity = state.RecordExists && state.State.IdentitySerial == pending.IdentitySerial;
        return pending.IdentitySerial != installed?.Serial || alreadyStagedForIdentity
            ? null
            : await Save(Lease(pending, operationId));
    }

    /// <inheritdoc/>
    public async Task<bool> Install(string stagingId, string operationId, FederationIdentityInstalled installed)
    {
        var current = await registry.GetInstalledIdentity();
        var ownsLiveLease = Owns(stagingId, operationId) && IsLive(state.State);
        if (!ownsLiveLease || state.State.IdentitySerial != current?.Serial)
        {
            return false;
        }

        // Keep the non-reentrant grain turn through the append so a takeover cannot race the install.
        await registry.Append("identity", installed);
        await state.ClearStateAsync();
        return true;
    }

    /// <inheritdoc/>
    public async Task Complete(string stagingId, string operationId, bool discard)
    {
        if (!Owns(stagingId, operationId))
        {
            return;
        }

        // An answer we can no longer install is effectively lost; retain the key for a retry.
        if (discard && IsLive(state.State))
        {
            await state.ClearStateAsync();
        }
        else
        {
            await Save(state.State with { OperationId = null, LeaseUntil = null });
        }
    }

    bool Owns(string stagingId, string operationId) =>
        state.RecordExists && state.State.StagingId == stagingId && state.State.OperationId == operationId;

    Task DiscardForOldIdentity(string? installedSerial) =>
        state.RecordExists && state.State.IdentitySerial != installedSerial ? state.ClearStateAsync() : Task.CompletedTask;

    bool IsLive(FederationPendingKeyState pending) => pending.LeaseUntil > timeProvider.GetUtcNow();

    FederationPendingKeyState Lease(FederationPendingKeyState pending, string operationId) =>
        pending with { OperationId = operationId, LeaseUntil = timeProvider.GetUtcNow() + LeaseDuration };

    async Task<FederationPendingKeyState> Save(FederationPendingKeyState pending)
    {
        var previous = state.State;
        state.State = pending;
        try
        {
            await state.WriteStateAsync();
            return pending;
        }
        catch
        {
            state.State = previous;
            throw;
        }
    }
}
