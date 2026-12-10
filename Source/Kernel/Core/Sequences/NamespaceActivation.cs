// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Dispatches a namespace-bound append to an event sequence activation that captured the namespace's current lifetime.
/// </summary>
/// <remarks>
/// An activation captures the namespace lifetime it was loaded in. The storage fence compares the presented token with
/// the namespace's current lifetime first, so <see cref="NamespaceIncarnationRequiresReactivation"/> only ever means
/// that a current token reached an activation loaded before the namespace was recreated, or before it existed. That
/// activation has written nothing and deactivates itself. The caller did nothing wrong, so the same call is dispatched
/// once more and lands on a fresh activation. A stale token is refused by the fence on every activation and is never
/// dispatched again.
/// </remarks>
internal static class NamespaceActivation
{
    /// <summary>
    /// Dispatches the append, and once more when the activation it reached must be reloaded.
    /// </summary>
    /// <param name="append">Dispatches the namespace-bound grain call.</param>
    /// <typeparam name="TResult">The type of append result.</typeparam>
    /// <returns>The outcome from the activation that handled the append.</returns>
    /// <exception cref="NamespaceIncarnationRequiresReactivation">The fresh activation was also stale.</exception>
    internal static async Task<TResult> OnCurrentActivation<TResult>(Func<Task<TResult>> append)
    {
        try
        {
            return await append();
        }
        catch (NamespaceIncarnationRequiresReactivation)
        {
            return await append();
        }
    }
}
