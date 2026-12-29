// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>Observes the routing inputs of the hierarchical resolver while retrying a reference.</summary>
internal sealed class StoredFutureKeyScope : IDisposable
{
    static readonly AsyncLocal<Routing?> _current = new();
    readonly Routing? _previous = _current.Value;
    readonly Routing _routing;

    /// <summary>Begins tracking routing inputs for the given released event.</summary>
    /// <param name="event">The event being retried.</param>
    internal StoredFutureKeyScope(AppendedEvent @event)
    {
        _routing = new(@event);
        _current.Value = _routing;
    }

    /// <summary>Gets the resolved parent and child routing inputs, when both are available.</summary>
    internal (Key Parent, Key Child)? Keys => _routing.Keys;

    /// <summary>Gets whether a routing input was certainly erased.</summary>
    internal bool ReadErasedKey => _routing.ReadErasedKey;

    /// <inheritdoc/>
    public void Dispose() => _current.Value = _previous;

    /// <summary>Rejects an erased property before it can supply a routing value.</summary>
    /// <param name="event">The event whose property is being read.</param>
    /// <param name="path">The routing input property path.</param>
    /// <exception cref="InvalidOperationException">The property supplying a routing input was erased.</exception>
    internal static void ObserveProperty(AppendedEvent @event, PropertyPath path)
    {
        if (_current.Value is not { } routing || !ReferenceEquals(@event, routing.Event) || routing.Keys is not null)
        {
            return;
        }

        if (@event.ErasedProperties.Any(erased => IsAtOrBelow(erased, path.Path) || IsAtOrBelow(path.Path, erased)))
        {
            routing.ReadErasedKey = true;
            throw new InvalidOperationException("A projection future routing value was erased.");
        }
    }

    /// <summary>Captures the key inputs, so the resolver can stop before it searches parent history or the sink.</summary>
    /// <param name="event">The event that supplied the keys.</param>
    /// <param name="parent">The parent key.</param>
    /// <param name="child">The child key.</param>
    /// <returns>True when the inputs were captured and nothing else is needed; otherwise false.</returns>
    internal static bool TryCapture(AppendedEvent @event, Key parent, Key child)
    {
        if (_current.Value is not { } routing || !ReferenceEquals(@event, routing.Event))
        {
            return false;
        }

        routing.Keys ??= (parent, child);
        return true;
    }

    static bool IsAtOrBelow(string path, string ancestor) => path == ancestor ||
        path.StartsWith(ancestor + ".", StringComparison.Ordinal) || path.StartsWith(ancestor + "[", StringComparison.Ordinal);

    sealed record Routing(AppendedEvent Event)
    {
        public (Key Parent, Key Child)? Keys { get; set; }

        public bool ReadErasedKey { get; set; }
    }
}
