// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Storage.InMemory.Security;

/// <summary>
/// Represents in-memory storage for the cluster's pending federation key.
/// </summary>
public sealed class FederationPendingKeyStorage : IFederationPendingKeyStorage
{
    volatile FederationPendingKeyState? _state;

    /// <inheritdoc/>
    public Task<FederationPendingKeyState?> Get() => Task.FromResult(_state);

    /// <inheritdoc/>
    public Task Save(FederationPendingKeyState state)
    {
        _state = state;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Delete()
    {
        _state = null;
        return Task.CompletedTask;
    }
}
