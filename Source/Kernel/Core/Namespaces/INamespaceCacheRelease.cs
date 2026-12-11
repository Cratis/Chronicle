// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Releases a removed namespace's caches across the cluster.</summary>
public interface INamespaceCacheRelease
{
    /// <summary>Requests cache release on every active silo and waits for acknowledgement within the budget.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The canonical namespace name.</param>
    /// <param name="budget">The time allowed for inventory and acknowledgements together.</param>
    /// <returns>Whether every listed active silo acknowledged the request.</returns>
    Task<bool> TryForgetEverywhere(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget);
}
