// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Security;
using Orleans.Storage;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Persists the pending federation key separately from the event log.
/// </summary>
/// <param name="storage">The underlying cluster storage.</param>
public sealed class FederationPendingKeysStorageProvider(IStorage storage) : IGrainStorage
{
    /// <inheritdoc/>
    public async Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        await storage.System.FederationPendingKeys.Delete();
        grainState.RecordExists = false;
        grainState.State = default;
    }

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actual = (grainState as IGrainState<FederationPendingKeyState>)!;
        var pending = await storage.System.FederationPendingKeys.Get();
        actual.State = pending ?? new();
        actual.RecordExists = pending is not null;
    }

    /// <inheritdoc/>
    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actual = (grainState as IGrainState<FederationPendingKeyState>)!;
        await storage.System.FederationPendingKeys.Save(actual.State!);
        actual.RecordExists = true;
    }
}
