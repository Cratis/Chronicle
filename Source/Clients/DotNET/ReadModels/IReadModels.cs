// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq.Expressions;
using System.Reactive.Subjects;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines a system that works with read models in the system.
/// </summary>
public interface IReadModels
{
    /// <summary>
    /// Gets the <see cref="IMaterializedReadModels"/> for working with materialized read model instances.
    /// </summary>
    IMaterializedReadModels Materialized { get; }

    /// <summary>
    /// Register the read models in the system.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    Task Register();

    /// <summary>
    /// Register a specific read model type.
    /// </summary>
    /// <typeparam name="TReadModel">The type of the read model to register.</typeparam>
    /// <returns>An awaitable task.</returns>
    /// <remarks>
    /// A read model that no projection or reducer in this client maintains yet, but that carries model-bound projection
    /// attributes, is registered explicitly: its model-bound projection is registered through
    /// <see cref="Projections.IProjections.Register{TReadModel}()"/>, which makes it behave exactly like a discovered
    /// read model from then on - including in the registration pass that runs when the connection is re-established.
    /// To register a read model with a projection defined in code rather than by attributes, use
    /// <see cref="Projections.IProjections.Register{TReadModel}(Action{Projections.IProjectionBuilderFor{TReadModel}}, Projections.ProjectionId?)"/>.
    /// </remarks>
    Task Register<TReadModel>();

    /// <summary>
    /// Get a read model instance by its key.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="key">The <see cref="ReadModelKey"/> to get instance for.</param>
    /// <param name="sessionId">Optional <see cref="ReadModelSessionId"/> to get for a specific session.</param>
    /// <returns>The read model instance, or null when no instance exists for the key (never created or removed) — consistently for both projection- and reducer-backed read models.</returns>
    /// <remarks>
    /// The exception is a projection with an initial model state that is folded on demand, such as a session read.
    /// It returns an instance holding the initial values, even when the key has no events.
    /// </remarks>
    Task<TReadModel> GetInstanceById<TReadModel>(ReadModelKey key, ReadModelSessionId? sessionId = null);

    /// <summary>
    /// Folds an instance of a read model declaring <see cref="EventStreamAttribute{TSource}"/> from one stream.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="eventSourceId">The owning event source id, also the model key.</param>
    /// <param name="eventStreamId">The stream id. The default id does not narrow by stream id.</param>
    /// <returns>The instance, or null when no matching events created it. This plain read supplies no append guard.</returns>
    /// <exception cref="DecisionReadRefused">The implementation does not support stream scope.</exception>
    Task<TReadModel> GetInstanceById<TReadModel>(EventSourceId eventSourceId, EventStreamId eventStreamId)
        => throw new DecisionReadRefused(DecisionReadRefusalReason.StreamScopeNotSupported, typeof(TReadModel));

    /// <summary>
    /// Get a read model instance by its key.
    /// </summary>
    /// <param name="readModelType">The read model type.</param>
    /// <param name="key">The <see cref="ReadModelKey"/> to get instance for.</param>
    /// <param name="sessionId">Optional <see cref="ReadModelSessionId"/> to get for a specific session.</param>
    /// <returns>The read model instance, or null when no instance exists for the key (never created or removed) — consistently for both projection- and reducer-backed read models.</returns>
    /// <remarks>
    /// The exception is a projection with an initial model state that is folded on demand, such as a session read.
    /// It returns an instance holding the initial values, even when the key has no events.
    /// </remarks>
    Task<object> GetInstanceById(Type readModelType, ReadModelKey key, ReadModelSessionId? sessionId = null);

    /// <summary>
    /// Get all instances of a read model by applying all events.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="eventCount">Optional maximum number of events to process. Defaults to <see cref="EventCount.Unlimited"/>.</param>
    /// <returns>Collection of read model instances.</returns>
    Task<IEnumerable<TReadModel>> GetInstances<TReadModel>(EventCount? eventCount = null);

    /// <summary>
    /// Observes the full collection of a projection- or reducer-backed read model, initially and after changes.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="filter">Optional filter, compiled once and applied client-side after release.</param>
    /// <returns>A subject that replays the latest collection. Its dedicated stream stops when the last subscriber leaves, on completion, or on disposal.</returns>
    /// <exception cref="UnknownReadModel">No projection or reducer handles the read model.</exception>
    /// <remarks>
    /// The default implementation refuses collection observation. Existing or custom implementations remain usable
    /// through the other members of this interface and must override this method to support collection observation.
    /// </remarks>
    /// <exception cref="ReadModelCannotBeObserved">The implementation does not support collection observation, or the read model is passive or targets an event sequence.</exception>
    ISubject<IEnumerable<TReadModel>> Observe<TReadModel>(Expression<Func<TReadModel, bool>>? filter = null)
        => throw new ReadModelCannotBeObserved(typeof(TReadModel), "this implementation does not support collection observation");

    /// <summary>
    /// Get snapshots of a read model grouped by CorrelationId by walking through events from the beginning.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model.</typeparam>
    /// <param name="readModelKey"><see cref="ReadModelKey"/> to get snapshots for.</param>
    /// <returns>Collection of <see cref="ReadModelSnapshot{TReadModel}"/>.</returns>
    /// <exception cref="Contracts.Queries.QueryFailed">The kernel fails or refuses the query.</exception>
    Task<IEnumerable<ReadModelSnapshot<TReadModel>>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey);

    /// <summary>
    /// Gets snapshots of a read model grouped by correlation id within an optional range and page limit.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="readModelKey">The instance key.</param>
    /// <param name="range">The range and paging options.</param>
    /// <returns>The page of snapshots and its continuation token, if any.</returns>
    /// <exception cref="ReadModelSnapshotsCannotBeBounded">The implementation or connected kernel does not support bounded snapshots.</exception>
    /// <exception cref="ReadModelSnapshotsRefused">The kernel refused the range or continuation.</exception>
    Task<ReadModelSnapshotPage<TReadModel>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey, ReadModelSnapshotRange range)
        => throw new ReadModelSnapshotsCannotBeBounded(typeof(TReadModel), "this implementation does not support bounded snapshots");

    /// <summary>
    /// Observe changes for a specific read model.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to observe changes for.</typeparam>
    /// <returns>An observable of <see cref="ReadModelChangeset{TReadModel}"/>.</returns>
    IObservable<ReadModelChangeset<TReadModel>> Watch<TReadModel>();

    /// <summary>
    /// Get the underlying <see cref="IReadModelWatcher{TReadModel}"/> for a specific read model.
    /// Useful when the caller needs explicit control over lifecycle or to await
    /// <see cref="IReadModelWatcher{TReadModel}.Subscribed"/> before producing events.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to get a watcher for.</typeparam>
    /// <returns>The <see cref="IReadModelWatcher{TReadModel}"/>.</returns>
    IReadModelWatcher<TReadModel> GetWatcherFor<TReadModel>();

    /// <summary>
    /// Dehydrate a session.
    /// </summary>
    /// <param name="sessionId">The <see cref="ReadModelSessionId"/> to dehydrate.</param>
    /// <param name="readModelType">Type of read model.</param>
    /// <param name="readModelKey"><see cref="ReadModelKey"/> to dehydrate for.</param>
    /// <returns>Awaitable task.</returns>
    Task DehydrateSession(ReadModelSessionId sessionId, Type readModelType, ReadModelKey readModelKey);

    /// <summary>
    /// Release (decrypt) compliance (<c language="csharp">[PII]</c>) and security (<c language="csharp">[Encrypted]</c>) annotated properties in a
    /// read model instance by deriving the subject from the instance itself.
    /// </summary>
    /// <remarks>
    /// The subject is resolved by looking for a property or constructor parameter decorated with <see cref="SubjectAttribute"/> that has a value,
    /// falling back to a property named <c language="csharp">Id</c> when the decorated value is null or otherwise not set. If no subject can be derived,
    /// or the read model has no compliance- or security-annotated properties, the original instance is returned unchanged.
    /// A warning is logged when schema metadata exists but no subject can be resolved.
    /// If decryption fails (e.g. the encryption key has been permanently deleted), the original instance is returned and
    /// the failure is logged.
    /// </remarks>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="instance">The read model instance to decrypt.</param>
    /// <returns>The decrypted instance, or the original when release is not applicable or fails.</returns>
    Task<TReadModel> Release<TReadModel>(TReadModel instance);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in a collection of read model instances.
    /// </summary>
    /// <remarks>
    /// The subject is derived from each instance individually. See <see cref="Release{TReadModel}(TReadModel)"/> for details.
    /// </remarks>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="instances">The collection of instances to decrypt.</param>
    /// <returns>The decrypted instances.</returns>
    Task<IEnumerable<TReadModel>> Release<TReadModel>(IEnumerable<TReadModel> instances);
}
