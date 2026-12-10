// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Tracks removal effects still running on this silo after their observation deadline.
/// </summary>
/// <param name="logger">The late completion diagnostic logger.</param>
[Singleton]
public sealed class NamespaceRemovalAbandonedEffects(ILogger<NamespaceRemovalAbandonedEffects> logger)
{
    readonly Lock _gate = new();
    readonly Dictionary<(EventStoreName EventStore, EventStoreNamespaceName Namespace, Guid Operation, NamespaceRemovalStage Stage), Task> _running = [];

    /// <summary>
    /// Tracks an unfinished effect until it completes, without advancing the persisted removal.
    /// </summary>
    /// <param name="key">The event store, canonical namespace, operation and stage of the effect.</param>
    /// <param name="effect">The outstanding provider task.</param>
    public void Track((EventStoreName EventStore, EventStoreNamespaceName Namespace, Guid Operation, NamespaceRemovalStage Stage) key, Task effect)
    {
        lock (_gate)
        {
            if (effect.IsCompleted || ReferenceEquals(_running.GetValueOrDefault(key), effect)) return;
            _running[key] = effect;
        }

        _ = effect.ContinueWith(
            completed => OnCompleted(key, completed),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Checks for an abandoned effect that is still running on this silo.
    /// </summary>
    /// <param name="key">The event store, canonical namespace, operation and stage of the effect.</param>
    /// <returns>Whether the tracked effect has not completed.</returns>
    public bool IsRunning((EventStoreName EventStore, EventStoreNamespaceName Namespace, Guid Operation, NamespaceRemovalStage Stage) key)
    {
        lock (_gate) return _running.TryGetValue(key, out var effect) && !effect.IsCompleted;
    }

    void OnCompleted((EventStoreName EventStore, EventStoreNamespaceName Namespace, Guid Operation, NamespaceRemovalStage Stage) key, Task completed)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_running.GetValueOrDefault(key), completed)) _running.Remove(key);
        }

        logger.AbandonedEffectCompleted(key.EventStore, key.Namespace, key.Operation, key.Stage, completed.IsFaulted, completed.Exception);
    }
}
