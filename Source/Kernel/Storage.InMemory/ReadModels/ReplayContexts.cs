// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.ReadModels;

/// <summary>
/// Represents an in-memory implementation of <see cref="IReplayContexts"/>.
/// </summary>
public sealed class ReplayContexts : IReplayContexts
{
    readonly ConcurrentDictionary<ReadModelIdentifier, ReplayContext> _contexts = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<ReplayContext>> GetAll() => Task.FromResult<IReadOnlyList<ReplayContext>>([.. _contexts.Values]);

    /// <inheritdoc/>
    public Task<ReplayContext> Establish(ReadModelType type, ReadModelContainerName containerName) => Establish(type, containerName, null);

    /// <inheritdoc/>
    public Task<ReplayContext> Establish(ReadModelType type, ReadModelContainerName containerName, Guid replayJobId) =>
        Establish(type, containerName, (Guid?)replayJobId);

    /// <inheritdoc/>
    public Task<Result<ReplayContext, GetContextError>> TryGet(ReadModelIdentifier readModel) =>
        Task.FromResult(
            _contexts.TryGetValue(readModel, out var context)
                ? Result.Success<ReplayContext, GetContextError>(context)
                : Result.Failed<ReplayContext, GetContextError>(GetContextError.NotFound));

    /// <inheritdoc/>
    public Task Evict(ReadModelIdentifier readModel)
    {
        _contexts.TryRemove(readModel, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Evict(ReadModelIdentifier readModel, Guid? replayJobId)
    {
        if (_contexts.TryGetValue(readModel, out var context) && context.ReplayJobId == replayJobId)
        {
            _contexts.TryRemove(new KeyValuePair<ReadModelIdentifier, ReplayContext>(readModel, context));
        }

        return Task.CompletedTask;
    }

    Task<ReplayContext> Establish(ReadModelType type, ReadModelContainerName containerName, Guid? replayJobId)
    {
        var replayStarted = DateTimeOffset.UtcNow;
        var rewoundCollectionsPrefix = $"{containerName}-";

        // The time alone names two replays of one read model started in the same second alike, and the second one's
        // promotion then fails renaming the read model to a revert container that already exists.
        var revertContainerName = $"{rewoundCollectionsPrefix}{replayStarted:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}";
        var context = new ReplayContext(type, containerName, revertContainerName, replayStarted) { ReplayJobId = replayJobId };
        _contexts[type.Identifier] = context;
        return Task.FromResult(context);
    }
}
