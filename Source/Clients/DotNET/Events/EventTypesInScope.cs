// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events;

/// <summary>
/// Holds the <see cref="IEventTypes"/> of the event store that is serializing or deserializing on the current thread.
/// </summary>
/// <remarks>
/// Serialization is synchronous, so the scope is thread bound and never spans an await.
/// </remarks>
internal static class EventTypesInScope
{
    [ThreadStatic]
    static IEventTypes? _current;

    /// <summary>
    /// Gets the <see cref="IEventTypes"/> in scope on the current thread, if any.
    /// </summary>
    internal static IEventTypes? Current => _current;

    /// <summary>
    /// Runs an action with the given <see cref="IEventTypes"/> in scope.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="eventTypes">The <see cref="IEventTypes"/> to put in scope.</param>
    /// <param name="action">The action to run.</param>
    /// <returns>The result of the action.</returns>
    internal static TResult Use<TResult>(IEventTypes eventTypes, Func<TResult> action)
    {
        var previous = _current;
        _current = eventTypes;
        try
        {
            return action();
        }
        finally
        {
            _current = previous;
        }
    }
}
