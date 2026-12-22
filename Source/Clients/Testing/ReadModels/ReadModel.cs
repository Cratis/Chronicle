// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Folds read models directly in specs without creating an event store or kernel.
/// </summary>
public static class ReadModel
{
    /// <summary>
    /// Folds the events through the discovered projection or reducer using a generated event source identifier.
    /// </summary>
    /// <typeparam name="TReadModel">The model to build.</typeparam>
    /// <param name="events">The events in the order they should be applied.</param>
    /// <returns>The resulting instance, or <see langword="null"/> if no instance remains.</returns>
    public static Task<TReadModel?> Fold<TReadModel>(params object[] events)
        where TReadModel : class => Fold<TReadModel>(EventSourceId.New(), events);

    /// <summary>
    /// Folds the events through the discovered projection or reducer for a single source.
    /// </summary>
    /// <typeparam name="TReadModel">The model to build.</typeparam>
    /// <param name="eventSourceId">The source identifier to use for every event.</param>
    /// <param name="events">The events in the order they should be applied.</param>
    /// <returns>The resulting instance, or <see langword="null"/> if no instance remains.</returns>
    public static Task<TReadModel?> Fold<TReadModel>(EventSourceId eventSourceId, params object[] events)
        where TReadModel : class => ReadModelFolder.Fold<TReadModel>(eventSourceId, events);

    /// <summary>
    /// Applies ordered CLR events to a nominated reducer, with synthetic sequence positions starting at zero.
    /// </summary>
    /// <typeparam name="TReducer">The reducer declaration.</typeparam>
    /// <typeparam name="TReadModel">The state maintained by the reducer.</typeparam>
    /// <param name="initial">The initial state, or <see langword="null"/> to start without an instance.</param>
    /// <param name="events">The events in the order they should be applied.</param>
    /// <returns>The resulting state, or <see langword="null"/> when the last transition deletes it.</returns>
    public static Task<TReadModel?> Reduce<TReducer, TReadModel>(TReadModel? initial, params object[] events)
        where TReadModel : class => ReadModelFolder.Reduce<TReducer, TReadModel>(initial, events);
}
