// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.Graphs;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Defines a projection.
/// </summary>
public interface IProjection
{
    /// <summary>
    /// Gets the <see cref="EventSequenceId"/> the projection is for.
    /// </summary>
    EventSequenceId EventSequenceId { get; }

    /// <summary>
    /// Gets the generation delivery policy for this projection tree.
    /// </summary>
    EventGenerationDelivery GenerationDelivery => EventGenerationDelivery.Compatibility;

    /// <summary>
    /// Gets the unique identifier of the <see cref="IProjection"/>.
    /// </summary>
    ProjectionId Identifier { get; }

    /// <summary>
    /// Gets the normalized definition fingerprint used to validate process-local pipelines.
    /// </summary>
    string DefinitionFingerprint { get; }

    /// <summary>
    /// Gets the graph mappings when the projection targets a graph instead of a document or relational read model.
    /// </summary>
    GraphProjectionPlan? Graph => null;

    /// <summary>
    /// Gets the initial state used for each model instance.
    /// </summary>
    ExpandoObject InitialModelState { get; }

    /// <summary>
    /// Gets the fully qualified path for the projection. Typically for child relationships, this will show the full path it applies to.
    /// </summary>
    ProjectionPath Path { get; }

    /// <summary>
    /// Gets the fully qualified <see cref="PropertyPath"/> that represents the array that children will be operated on. Only applies to child projections.
    /// </summary>
    PropertyPath ChildrenPropertyPath { get; }

    /// <summary>
    /// Gets the <see cref="PropertyPath"/> that identifies items in the children collection. Only applies to child projections.
    /// </summary>
    PropertyPath IdentifiedByProperty { get; }

    /// <summary>
    /// Gets whether or not there is a parent.
    /// </summary>
    bool HasParent { get; }

    /// <summary>
    /// Gets a value indicating whether every event type this projection handles — including those folded in from
    /// child projections — resolves its read-model key directly to the event's own event source id.
    /// </summary>
    /// <remarks>
    /// When <see langword="true"/>, events for different event source ids always target different read-model
    /// documents, so the pipeline may serialize its read-modify-write cycle striped per event source id instead of
    /// across the whole projection. It is <see langword="false"/> for any projection that can collapse distinct
    /// event sources onto one document — constant keys, joins, parent/child hierarchies, or keys read from event
    /// content — for which the pipeline keeps the coarse whole-projection lock.
    /// </remarks>
    bool IsEventSourceKeyed { get; }

    /// <summary>
    /// Gets a value indicating whether writes to the read model are made with optimistic revision checks (<see cref="Storage.Sinks.SinkWriteMode.FencedGlobal"/>).
    /// </summary>
    /// <remarks>
    /// True only for a globally scoped projection that is event source keyed and holds nothing but property mappings:
    /// no joins, children, removals or nested clearing. Other global projections keep writing as they always did.
    /// </remarks>
    bool SupportsFencedGlobalWrites => false;

    /// <summary>
    /// Gets a value indicating whether writes to the read model are made exactly once per event (<see cref="Storage.Sinks.SinkWriteMode.ExactlyOnce"/>).
    /// </summary>
    /// <remarks>
    /// True only for a namespaced projection that is not event source keyed and holds nothing but root property mappings: no
    /// joins, children, removals or update-only handlers. Such a projection collapses several event sources onto one document,
    /// where the document's own watermark cannot tell a redelivery from a retried partition.
    /// </remarks>
    bool SupportsExactlyOnceWrites => false;

    /// <summary>
    /// Gets whether the root and its joins can be written in one cycle, keyed by the incoming event source.
    /// </summary>
    bool SupportsExactlyOnceJoinWrites => false;

    /// <summary>
    /// Gets why a globally scoped projection cannot use <see cref="SupportsFencedGlobalWrites"/>; null when it can, or when it is not global.
    /// </summary>
    string? FencedGlobalIneligibilityReason => null;

    /// <summary>
    /// Gets a value indicating whether the projection subscribes to every event type in the system, including
    /// ones that did not exist yet when the projection was created.
    /// </summary>
    bool SubscribesToAllEvents { get; }

    /// <summary>
    /// Gets the parent projection - if any.
    /// </summary>
    IProjection? Parent { get; }

    /// <summary>
    /// Gets the <see cref="ReadModelDefinition"/> for the root read model.
    /// </summary>
    ReadModelDefinition ReadModel { get; }

    /// <summary>
    /// Gets the <see cref="JsonSchema"/> representing the target for this projection.
    /// </summary>
    JsonSchema TargetReadModelSchema { get; }

    /// <summary>
    /// Gets whether or not the projection is rewindable.
    /// </summary>
    bool IsRewindable { get; }

    /// <summary>
    /// Gets the <see cref="ProjectionScope"/> the projection materializes its read model in.
    /// </summary>
    /// <remarks>
    /// A projection is observed per namespace regardless of scope. What the scope decides is which namespace's
    /// sink the pipeline writes to - a globally scoped projection resolves its sink at event store level, so
    /// every namespace's observer accumulates into one instance.
    /// </remarks>
    ProjectionScope Scope { get; }

    /// <summary>
    /// Gets whether the projection is one variant of a mutually exclusive group.
    /// </summary>
    /// <remarks>
    /// An instance of a variant exists only from an event that creates it until an event that removes it, so an
    /// event that only affects its children never creates one, and its children are restored from the events its
    /// event source holds when it is created.
    /// </remarks>
    bool IsVariant => false;

    /// <summary>
    /// Gets whether properties should be auto-mapped from events at the projection level.
    /// </summary>
    AutoMap AutoMap { get; }

    /// <summary>
    /// Gets the read model property names excluded from auto-mapping even when <see cref="AutoMap"/> is enabled.
    /// </summary>
    IReadOnlySet<string> NoAutoMapProperties { get; }

    /// <summary>
    /// Gets the <see cref="IObservable{T}">observable</see> <see cref="ProjectionEventContext">event</see>.
    /// </summary>
    IObservable<ProjectionEventContext> Event { get; }

    /// <summary>
    /// Gets the <see cref="IDictionary{TKey,TValue}"/> of <see cref="EventType"/> to <see cref="ProjectionOperationType"/> mapping.
    /// </summary>
    IDictionary<EventType, ProjectionOperationType> OperationTypes { get; }

    /// <summary>
    /// Gets the <see cref="EventType">event types</see> the projection can handle.
    /// </summary>
    IEnumerable<EventType> EventTypes { get; }

    /// <summary>
    /// Gets the <see cref="EventType">event types</see> that are exclusive to this projection and not including any of the child projections.
    /// </summary>
    IEnumerable<EventType> OwnEventTypes { get; }

    /// <summary>
    /// Gets the <see cref="EventTypeWithKeyResolver"/> collection.
    /// </summary>
    IEnumerable<EventTypeWithKeyResolver> EventTypesWithKeyResolver { get; }

    /// <summary>
    /// Gets the collection of <see cref="IProjection">child projections</see>.
    /// </summary>
    IEnumerable<IProjection> ChildProjections { get; }

    /// <summary>
    /// Selects and releases a stored event for a key or join clause.
    /// </summary>
    /// <param name="pin">The clause's event type and generation.</param>
    /// <param name="event">The stored event.</param>
    /// <returns>The event released at the clause's generation.</returns>
    Task<AppendedEvent> ReleaseEvent(EventType pin, AppendedEvent @event) => Task.FromResult(@event);

    /// <summary>
    /// Apply a filter to an <see cref="IObservable{EventContext}"/> with the event types the <see cref="Projection"/> is interested in.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{EventContext}"/> to filter.</param>
    /// <returns>Filtered <see cref="IObservable{EventContext}"/>.</returns>
    IObservable<ProjectionEventContext> FilterEventTypes(IObservable<ProjectionEventContext> observable);

    /// <summary>
    /// Apply a filter to an <see cref="IObservable{Event}"/> with the event types the <see cref="Projection"/> is interested in.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{Event}"/> to filter.</param>
    /// <returns>Filtered <see cref="IObservable{Event}"/>.</returns>
    IObservable<AppendedEvent> FilterEventTypes(IObservable<AppendedEvent> observable);

    /// <summary>
    /// Provides the projection with a new <see cref="AppendedEvent"/>.
    /// </summary>
    /// <param name="context"><see cref="ProjectionEventContext"/> to work with.</param>
    void OnNext(ProjectionEventContext context);

    /// <summary>
    /// Provides the projection with an event handled by one of its descendants, without projecting it at this level.
    /// </summary>
    /// <param name="context"><see cref="ProjectionEventContext"/> to work with.</param>
    /// <remarks>
    /// Only the mappings this level applies to its descendants' events run - every-event mappings that include children.
    /// Used when a descendant's event is projected outside the normal top-down handling, such as when a deferred future
    /// resolves.
    /// </remarks>
    void OnDescendantEvent(ProjectionEventContext context);

    /// <summary>
    /// Checks whether the projection will accept a specific event type.
    /// </summary>
    /// <param name="eventType"><see cref="EventType"/> to check.</param>
    /// <returns>True if it does, false if not.</returns>
    bool Accepts(EventType eventType);

    /// <summary>
    /// Get whether there is a key resolver for a specific <see cref="EventType"/>.
    /// </summary>
    /// <param name="eventType"><see cref="EventType"/> to check.</param>
    /// <returns>True if there is, false if not.</returns>
    bool HasKeyResolverFor(EventType eventType);

    /// <summary>
    /// Get the <see cref="ValueProvider{Event}"/> associated with a given <see cref="EventType"/>.
    /// </summary>
    /// <param name="eventType"><see cref="EventType"/> to get for.</param>
    /// <returns>The <see cref="KeyResolver"/>.</returns>
    KeyResolver GetKeyResolverFor(EventType eventType);

    /// <summary>
    /// Gets the <see cref="ProjectionOperationType"/> for a given <see cref="EventType"/> affecting the projection.
    /// </summary>
    /// <param name="eventType"><see cref="EventType"/> to get for.</param>
    /// <returns><see cref="ProjectionOperationType"/>.</returns>
    ProjectionOperationType GetOperationTypeFor(EventType eventType);

    /// <summary>
    /// Sets the <see cref="KeyResolver"/> used for events reached by subscribing to every event type.
    /// </summary>
    /// <param name="keyResolver">The <see cref="KeyResolver"/> to use.</param>
    /// <remarks>
    /// Set after construction rather than through it, because resolving a key expression needs the projection the
    /// key belongs to - which does not exist yet while that projection is being constructed.
    /// </remarks>
    /// <param name="resolvesToEventSourceId">Whether that resolver resolves to the event source id.</param>
    void SetAllEventsKeyResolver(KeyResolver keyResolver, bool resolvesToEventSourceId);

    /// <summary>
    /// Set event types with key resolvers for the projection.
    /// </summary>
    /// <param name="eventTypesWithKeyResolver">Collection of <see cref="EventTypeWithKeyResolver"/>.</param>
    /// <param name="ownEventTypes">Collection of <see cref="EventType"/> that is only for this projection without not any children.</param>
    /// <param name="operationTypes">Dictionary mapping <see cref="EventType"/> to <see cref="ProjectionOperationType"/>.</param>
    void SetEventTypesWithKeyResolvers(
        IEnumerable<EventTypeWithKeyResolver> eventTypesWithKeyResolver,
        IEnumerable<EventType> ownEventTypes,
        IDictionary<EventType, ProjectionOperationType> operationTypes);

    /// <summary>
    /// Set the parent <see cref="IProjection"/>.
    /// </summary>
    /// <param name="projection">The parent <see cref="IProjection"/>.</param>
    void SetParent(IProjection projection);
}
