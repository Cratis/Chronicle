// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Security;

/// <summary>
/// Defines storage for the cluster's single pending federation key.
/// </summary>
public interface IFederationPendingKeyStorage
{
    /// <summary>
    /// Gets the pending key state.
    /// </summary>
    /// <returns>The pending key state, or null when no key is staged.</returns>
    Task<FederationPendingKeyState?> Get();

    /// <summary>
    /// Saves the pending key state, replacing any previously stored state.
    /// </summary>
    /// <param name="state">The state to save.</param>
    /// <returns>Awaitable task.</returns>
    Task Save(FederationPendingKeyState state);

    /// <summary>
    /// Deletes the stored pending key state, if any.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Delete();
}
