// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Serializes changes to the pending federation key across silos.
/// </summary>
/// <param name="state">The deletable pending key state.</param>
/// <param name="registry">The registry of installed identities.</param>
public sealed class FederationPendingKeys(
    [PersistentState(nameof(FederationPendingKeyState), WellKnownGrainStorageProviders.FederationPendingKeys)] IPersistentState<FederationPendingKeyState> state,
    IFederationCertificateRegistry registry) : Grain, IFederationPendingKeys
{
    /// <inheritdoc/>
    public async Task<FederationPendingKeyState?> Get(string reason, DateTimeOffset notBefore)
    {
        if (!state.RecordExists)
        {
            return null;
        }

        var pending = state.State;
        var installed = await registry.GetInstalledIdentity();
        var isForCurrentAttempt = pending.IdentitySerial == installed?.Serial && pending.Reason == reason;
        if (!isForCurrentAttempt || pending.StagedAt < notBefore)
        {
            await state.ClearStateAsync();
            return null;
        }

        return pending;
    }

    /// <inheritdoc/>
    public async Task<bool> Stage(FederationPendingKeyState pending)
    {
        var installed = await registry.GetInstalledIdentity();
        var alreadyStagedForIdentity = state.RecordExists && state.State.IdentitySerial == pending.IdentitySerial;
        if (pending.IdentitySerial != installed?.Serial || alreadyStagedForIdentity)
        {
            return false;
        }

        var previous = state.State;
        state.State = pending;
        try
        {
            await state.WriteStateAsync();
            return true;
        }
        catch
        {
            state.State = previous;
            throw;
        }
    }

    /// <inheritdoc/>
    public Task Clear(string? stagingId = null) =>
        state.RecordExists && (stagingId is null || state.State.StagingId == stagingId)
            ? state.ClearStateAsync()
            : Task.CompletedTask;
}
