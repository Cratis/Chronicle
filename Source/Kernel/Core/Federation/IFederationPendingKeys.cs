// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Defines the single cluster-wide slot for the pending federation enrollment or renewal key.
/// </summary>
public interface IFederationPendingKeys : IGrainWithStringKey
{
    /// <summary>
    /// The grain key.
    /// </summary>
    const string Key = "pending-identity";

    /// <summary>
    /// Gets the staged key, deleting it if it no longer applies.
    /// </summary>
    /// <param name="reason">What the key is for.</param>
    /// <param name="notBefore">Keys staged before this instant are expired.</param>
    /// <returns>The protected key state, or null when no applicable key is staged.</returns>
    Task<FederationPendingKeyState?> Get(string reason, DateTimeOffset notBefore);

    /// <summary>
    /// Stages a key for the currently installed identity if no key is already staged for that identity.
    /// </summary>
    /// <param name="pending">The protected key state, bound to the identity observed by the caller.</param>
    /// <returns>Whether the key was staged.</returns>
    Task<bool> Stage(FederationPendingKeyState pending);

    /// <summary>
    /// Deletes the staged key.
    /// </summary>
    /// <param name="stagingId">If supplied, only delete the key with this staging identifier.</param>
    /// <returns>Awaitable task.</returns>
    Task Clear(string? stagingId = null);
}
