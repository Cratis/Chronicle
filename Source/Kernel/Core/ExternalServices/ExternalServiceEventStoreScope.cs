// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents the event store whose capture is calling an external service. A call that is not built by the caller - a gRPC call
/// made through a channel - cannot carry it as a request option, so it is carried alongside the call and put on each request by
/// <see cref="ExternalServiceEventStoreHandler"/>, where the target policy and the connection reads it.
/// </summary>
public static class ExternalServiceEventStoreScope
{
    static readonly AsyncLocal<EventStoreName?> _current = new();

    /// <summary>
    /// Gets the event store of the call in progress, if any.
    /// </summary>
    public static EventStoreName? Current => _current.Value;

    /// <summary>
    /// Enter the scope of an event store for the calls made until the returned scope is disposed.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the calls are made for.</param>
    /// <returns>An <see cref="IDisposable"/> that leaves the scope.</returns>
    public static IDisposable Enter(EventStoreName eventStore)
    {
        var previous = _current.Value;
        _current.Value = eventStore;
        return new Scope(previous);
    }

    sealed class Scope(EventStoreName? previous) : IDisposable
    {
        public void Dispose() => _current.Value = previous;
    }
}
