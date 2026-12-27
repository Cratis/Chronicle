// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Defines a context for a MongoDB collection used by <see cref="Sink"/>.
/// </summary>
public interface ISinkCollections
{
    /// <summary>
    /// Gets the name of the collection a rebuilt replay collection is renamed to while it is being promoted to the primary collection.
    /// </summary>
    /// <remarks>
    /// The collection exists from the moment a promotion claims the replay collection until it has been renamed into place,
    /// and is left behind when the promotion is cut short. A promotion is therefore in progress only while the promoting
    /// collection exists and the primary collection does not.
    /// </remarks>
    string PromotingCollectionName { get; }

    /// <summary>
    /// Revalidates the database-local marker before admitting a retained pipeline operation.
    /// </summary>
    /// <returns>The admission task.</returns>
    Task EnsureProvenance() => Task.CompletedTask;

    /// <summary>
    /// Gets the <see cref="IMongoCollection{TDocument}"/> used by the <see cref="Sink"/>.
    /// </summary>
    /// <returns><see cref="IMongoCollection{T}"/> for the state.</returns>
    IMongoCollection<BsonDocument> GetCollection();

    /// <summary>
    /// Gets the <see cref="IMongoCollection{TDocument}"/> with a specific name.
    /// </summary>
    /// <param name="collectionName">The name of the collection to get.</param>
    /// <returns><see cref="IMongoCollection{T}"/> for the specified collection.</returns>
    IMongoCollection<BsonDocument> GetCollection(string collectionName);

    /// <summary>
    /// Signals that a replay is about to begin.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task BeginReplay(ReplayContext context);

    /// <summary>
    /// Signals that a replay is about to resume.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task ResumeReplay(ReplayContext context);

    /// <summary>
    /// Signals that a replay has ended.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task EndReplay(ReplayContext context);

    /// <summary>
    /// Leaves replay mode without promoting the replay collection.
    /// </summary>
    /// <remarks>
    /// Used when a replay cannot be ended cleanly. Writes go to the primary collection again, and the replay collection
    /// is left as it is until the next replay begins and clears it.
    /// </remarks>
    void AbandonReplay();

    /// <summary>
    /// Prepare the sink for an initial run.
    /// </summary>
    /// <remarks>
    /// Typically the sink will clear out any existing data. This is to be able to guarantee
    /// the idempotency of the projection.
    /// </remarks>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task PrepareInitialRun();

    /// <summary>
    /// Remove a collection by name.
    /// </summary>
    /// <param name="collectionName">The collection name.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task Remove(ReadModelContainerName collectionName);

    /// <summary>
    /// Get whether a collection exists.
    /// </summary>
    /// <param name="collectionName">The collection name.</param>
    /// <returns>The <see cref="ContainerPresence"/> of the collection.</returns>
    Task<ContainerPresence> GetContainerPresence(ReadModelContainerName collectionName) => Task.FromResult(ContainerPresence.Unknown);
}
