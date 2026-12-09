// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>
/// Provides awaitable access to the event store configured for the current scope.
/// </summary>
public interface IEventStoreAccessor
{
    /// <summary>
    /// Gets the namespace selected when this accessor was first resolved in the scope. It is the namespace of
    /// the current observer delivery for the configured event store, if any, or the result of
    /// <see cref="IEventStoreNamespaceResolver.Resolve"/> otherwise.
    /// </summary>
    EventStoreNamespaceName Namespace { get; }

    /// <summary>
    /// Gets the event store. Returns an already-completed task if the store is open; otherwise, asynchronously
    /// waits for the client's shared open, including connection and registration.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels only this caller's wait, not the shared open.</param>
    /// <returns>The event store for the scope's namespace.</returns>
    /// <exception cref="OperationCanceledException">The caller's wait was canceled.</exception>
    /// <remarks>
    /// An open failure is propagated, not cached by the accessor. The next call in this scope or a new one can retry.
    /// </remarks>
    Task<IEventStore> GetEventStore(CancellationToken cancellationToken = default);
}
