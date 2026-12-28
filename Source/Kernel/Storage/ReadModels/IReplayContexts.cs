// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.ReadModels;

/// <summary>
/// Defines a system for working with <see cref="ReplayContext"/>.
/// </summary>
public interface IReplayContexts
{
    /// <summary>
    /// Reads all durable legacy replay contexts without changing them.
    /// </summary>
    /// <returns>The current replay contexts.</returns>
    /// <exception cref="NotSupportedException">The provider has not implemented this optional capability.</exception>
    Task<IReadOnlyList<ReplayContext>> GetAll() => throw new NotSupportedException("The provider does not support legacy replay inventory.");

    /// <summary>
    /// Establish a <see cref="ReplayContext"/> for a given <see cref="ReadModelDefinition"/> and <see cref="ObserverKey"/> .
    /// </summary>
    /// <param name="type">The <see cref="ReadModelType"/> of the read model being replayed.</param>
    /// <param name="containerName">The <see cref="ReadModelContainerName"/> the context is for.</param>
    /// <returns>A <see cref="ReplayContext"/> for the model.</returns>
    Task<ReplayContext> Establish(ReadModelType type, ReadModelContainerName containerName);

    /// <summary>
    /// Establish a replay context owned by a specific replay job.
    /// </summary>
    /// <param name="type">The type of the read model being replayed.</param>
    /// <param name="containerName">The container name the context is for.</param>
    /// <param name="replayJobId">The replay job that owns the context.</param>
    /// <returns>The newly established replay context.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support job-owned replay contexts.</exception>
    Task<ReplayContext> Establish(ReadModelType type, ReadModelContainerName containerName, Guid replayJobId) =>
        throw new NotSupportedException();

    /// <summary>
    /// Establish a <see cref="ReplayContext"/> for a given <see cref="ReadModelDefinition"/>.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> the context is for.</param>
    /// <returns>A <see cref="ReplayContext"/> for the model.</returns>
    Task<Result<ReplayContext, GetContextError>> TryGet(ReadModelIdentifier readModel);

    /// <summary>
    /// Evict a <see cref="ReplayContext"/> for a given <see cref="ObserverKey"/>.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> the context is for.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task Evict(ReadModelIdentifier readModel);

    /// <summary>
    /// Evict the replay context only if it is still owned by the given replay job.
    /// </summary>
    /// <param name="readModel">The read model the context is for.</param>
    /// <param name="replayJobId">The expected replay job, or null for a context without a job identity.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support conditional eviction.</exception>
    Task Evict(ReadModelIdentifier readModel, Guid? replayJobId) => throw new NotSupportedException();
}
