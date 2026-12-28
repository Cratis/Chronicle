// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.ReadModels;

/// <summary>
/// Defines a storage system for working with <see cref="ReplayContext"/>.
/// </summary>
public interface IReplayContextsStorage
{
    /// <summary>
    /// Reads all durable legacy replay contexts without changing them.
    /// </summary>
    /// <returns>The current replay contexts.</returns>
    /// <exception cref="NotSupportedException">The provider has not implemented this optional capability.</exception>
    Task<IReadOnlyList<ReplayContext>> GetAll() => throw new NotSupportedException("The provider does not support legacy replay inventory.");

    /// <summary>
    /// Save a replay context.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> to save.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task Save(ReplayContext context);

    /// <summary>
    /// Try to get the replay context for a given observer.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> to get the context for.</param>
    /// <returns><see cref="Result"/> of either the <see cref="ReplayContext"/> or an error.</returns>
    Task<Result<ReplayContext, GetContextError>> TryGet(ReadModelIdentifier readModel);

    /// <summary>
    /// Remove a replay context.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> to get the context for.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(ReadModelIdentifier readModel);

    /// <summary>
    /// Atomically remove the context only if it still belongs to the expected replay job.
    /// </summary>
    /// <param name="readModel">The read model the context is for.</param>
    /// <param name="replayJobId">The expected replay job, or null for a context without a job identity.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support conditional removal.</exception>
    Task Remove(ReadModelIdentifier readModel, Guid? replayJobId) => throw new NotSupportedException();
}
