// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Reflection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Extension methods for building up a projection.
/// </summary>
public static class ProjectionEventContextExtensions
{
    /// <summary>
    /// Filter an observable for a specific <see cref="EventType"/>.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to filter.</param>
    /// <param name="eventType"><see cref="EventType"/> to filter for.</param>
    /// <param name="generationDelivery">Whether dispatch must match the clause's generation.</param>
    /// <returns>Filtered <see cref="IObservable{T}"/>.</returns>
    public static IObservable<ProjectionEventContext> WhereEventTypeEquals(
        this IObservable<ProjectionEventContext> observable, EventType eventType, EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility)
    {
        return observable.Where(_ => _.Event.Context.EventType.Id == eventType.Id &&
            (generationDelivery != EventGenerationDelivery.Pinned || _.Event.Context.EventType.Generation == eventType.Generation));
    }

    /// <summary>
    /// Join with an event.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="onModelProperty">The property on the model to join on.</param>
    /// <returns>A new observable for the Join operation.</returns>
    public static IObservable<ProjectionEventContext> Join(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath onModelProperty) => Join(observable, onModelProperty, false);

    /// <summary>
    /// Join with an event, preserving whether a keyed From at this level also consumes it.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="onModelProperty">The property on the model to join on.</param>
    /// <param name="hasKeyedFrom">Whether the same event is also projected through a keyed From at this level.</param>
    /// <returns>A new observable for the Join operation.</returns>
    public static IObservable<ProjectionEventContext> Join(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath onModelProperty,
        bool hasKeyedFrom)
    {
        return Observable.Create<ProjectionEventContext>(observer =>
            observable.Subscribe(
                ProjectionDispatch.Guard(_ =>
                {
                    var changeset = _.Changeset.Join(onModelProperty, _.JoinKey ?? _.Key.Value, _.Key.ArrayIndexers);
                    if (hasKeyedFrom)
                    {
                        // Join creates the outer change before the child changeset receives its mappings.
                        // Preserve the From origin so sinks can distinguish a keyed write from a join-only
                        // event whose direct all-event changes must not upsert a phantom root.
                        _.Changeset.Changes.OfType<Joined>().Last().HasKeyedFrom = true;
                    }

                    observer.OnNext(_ with { Changeset = changeset });
                }),
                observer.OnError,
                observer.OnCompleted));
    }

    /// <summary>
    /// Resolve a join for events that has happened.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="eventSequenceStorage"><see cref="IEventSequenceStorage"/> for getting the event in the past.</param>
    /// <param name="joinEventType">Type of event to be joined.</param>
    /// <param name="onModelProperty">The property on the model to join on.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="eventCompliance">Optional handler for releasing a stored join event's compliance and security fields before projecting it.</param>
    /// <param name="joinEventSchema">Optional schema for the stored join event.</param>
    /// <param name="releasePinnedEvent">Optional release boundary replacing the built-in release, for example to select a pinned generation.</param>
    /// <param name="forProjection">Optional preparation of the released join event for the projection.</param>
    /// <param name="fillStoredEvent">Optional default fill using the effective schema when neither release path applies.</param>
    /// <returns>A new observable for the ResolveJoin operation.</returns>
    public static IObservable<ProjectionEventContext> ResolveJoin(
        this IObservable<ProjectionEventContext> observable,
        IEventSequenceStorage eventSequenceStorage,
        EventType joinEventType,
        PropertyPath onModelProperty,
        ILogger logger,
        IEventCompliance? eventCompliance = null,
        JsonSchema? joinEventSchema = null,
        Func<AppendedEvent, Task<AppendedEvent>>? releasePinnedEvent = null,
        Func<AppendedEvent, AppendedEvent>? forProjection = null,
        Func<AppendedEvent, Task<AppendedEvent>>? fillStoredEvent = null)
    {
        // Note: TryGetLastEventBefore is awaited synchronously here because this runs inside the
        // synchronous Rx Subject pipeline. HandleEvent.Perform commits the changeset immediately
        // after projection.OnNext() returns, so the join resolution must complete synchronously.
        // A proper async refactor would require restructuring the entire projection pipeline.
        // See: https://github.com/Cratis/Chronicle/issues/50
        //
        // The Task.Run wrapper hops to a thread-pool thread before blocking on GetResult().
        // Without it, EF Core continuations targeting a captured SynchronizationContext (which on
        // Orleans is the grain's task scheduler the current thread is already blocked on) would
        // deadlock — SQLite's in-process I/O completes synchronously enough to hide this, but
        // PostgreSQL / SQL Server reliably hang every join-event subscriber the first time the
        // continuation tries to schedule itself back onto the blocked scheduler.
        return Observable.Create<ProjectionEventContext>(observer =>
            observable.Subscribe(
                ProjectionDispatch.Guard(context =>
                {
                    var onValue = onModelProperty.GetValue(context.Changeset.CurrentState, context.Key.ArrayIndexers);
                    if (onValue is null) return;

#pragma warning disable CA2007
                    var tryGetLastEvent = Task.Run(() => eventSequenceStorage.TryGetLastEventBefore(
                        joinEventType.Id,
                        onValue.ToString()!,
                        context.JoinsResolvedBefore ?? context.EventSequenceNumber)).GetAwaiter().GetResult();
#pragma warning restore CA2007

                    tryGetLastEvent.Switch(
                        maybeLastEvent =>
                        {
                            if (!maybeLastEvent.HasValue) return;
                            var releasedEvent = ReleaseJoinEvent((AppendedEvent)maybeLastEvent, eventCompliance, joinEventSchema, releasePinnedEvent, fillStoredEvent);
                            var lastEvent = forProjection?.Invoke(releasedEvent) ?? releasedEvent;

                            var changeset = context.Changeset.ResolvedJoin(
                                onModelProperty,
                                context.Key.Value,
                                lastEvent,
                                context.Key.ArrayIndexers);
                            observer.OnNext(context with
                            {
                                Event = lastEvent,
                                Changeset = changeset
                            });
                        },
                        error =>
                        {
                            logger.ResolveJoinFailed(error);
                            ExceptionDispatchInfo.Throw(error);
                        });
                }),
                observer.OnError,
                observer.OnCompleted));
    }

    /// <summary>
    /// Project properties from event onto model or child model.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="childrenProperty">The property in which children are stored on the object.</param>
    /// <param name="identifiedByProperty">The property that identifies a child.</param>
    /// <param name="propertyMappers">PropertyMappers used to map from the event to the child object.</param>
    /// <param name="childInitialState">Optional initial state for new child items. Used to pre-initialize nested collections.</param>
    /// <param name="subscriptions">Optional <see cref="CompositeDisposable"/> that receives ownership of the subscription, enabling explicit disposal.</param>
    /// <param name="ordering">Optional <see cref="ChildrenOrdering"/> deciding where new children are inserted. Appended when null.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> Project(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath childrenProperty,
        PropertyPath identifiedByProperty,
        IEnumerable<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappers,
        ExpandoObject? childInitialState = null,
        CompositeDisposable? subscriptions = null,
        ChildrenOrdering? ordering = null)
    {
        IDisposable subscription;
        if (childrenProperty.IsRoot)
        {
            subscription = observable.Subscribe(ProjectionDispatch.Guard(context =>
                context.Changeset.SetProperties(propertyMappers, context.Key.ArrayIndexers)));
        }
        else
        {
            subscription = observable.Subscribe(ProjectionDispatch.Guard(context =>
                ProjectToChild(context, childrenProperty, identifiedByProperty, propertyMappers, childInitialState, ordering)));
        }

        subscriptions?.Add(subscription);
        return observable;
    }

    /// <summary>
    /// Add a child from the value of an event property.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="childrenProperty">The property in which children are stored on the object.</param>///
    /// <param name="valueProvider">The <see cref="ValueProvider{T}"/> for getting the value from the event.</param>
    /// <param name="ordering">Optional <see cref="ChildrenOrdering"/> deciding where new children are inserted. Appended when null.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> AddChildFromEventProperty(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath childrenProperty,
        ValueProvider<AppendedEvent> valueProvider,
        ChildrenOrdering? ordering = null)
    {
        return observable.Do(ProjectionDispatch.Guard(_ =>
        {
            var value = valueProvider(_.Event);
            if (!value.GetType().IsAPrimitiveType())
            {
                value = value is ExpandoObject content ? content.Clone() : value.AsExpandoObject();
            }

            _.Changeset.AddChild(childrenProperty, value, ordering);
        }));
    }

    /// <summary>
    /// Remove item based on event.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> Remove(this IObservable<ProjectionEventContext> observable) =>
        observable.Do(ProjectionDispatch.Guard(_ => _.Changeset.Remove()));

    /// <summary>
    /// Remove child based on event.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="childrenProperty">The property in which children are stored on the object.</param>
    /// <param name="identifiedByProperty">The property that identifies a child.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> RemoveChild(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath childrenProperty,
        PropertyPath identifiedByProperty)
    {
        return observable.Do(ProjectionDispatch.Guard(_ =>
        {
            var resolvedChildrenProperty = ResolvedCollectionPath.ForChild(childrenProperty, _.Key.ArrayIndexers);
            var items = _.Changeset.InitialState.EnsureCollection<object>(resolvedChildrenProperty, _.Key.ArrayIndexers);
            var childrenPropertyIndexer = _.Key.ArrayIndexers.GetFor(resolvedChildrenProperty);
            if (identifiedByProperty.IsSet &&
                items.Contains(identifiedByProperty, childrenPropertyIndexer.Identifier))
            {
                _.Changeset.RemoveChild(
                    resolvedChildrenProperty,
                    identifiedByProperty,
                    childrenPropertyIndexer.Identifier,
                    _.Key.ArrayIndexers);
            }
        }));
    }

    /// <summary>
    /// Remove children from all projections that has a child that is identified by the event.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="childrenProperty">The property in which children are stored on the object.</param>
    /// <param name="identifiedByProperty">The property that identifies a child.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> RemoveChildFromAll(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath childrenProperty,
        PropertyPath identifiedByProperty) =>
        observable.Do(ProjectionDispatch.Guard(_ => _.Changeset.RemoveChildFromAll(childrenProperty, identifiedByProperty, _.Key.Value, _.Key.ArrayIndexers)));

    /// <summary>
    /// Project properties from event onto a nested single-object model.
    /// The property mappers must already include the full path prefix to the nested object.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="propertyMappers">PropertyMappers used to map from the event to the nested object (paths include nested prefix).</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> ProjectNested(
        this IObservable<ProjectionEventContext> observable,
        IEnumerable<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappers) =>
        observable.Do(ProjectionDispatch.Guard(context => context.Changeset.SetProperties(propertyMappers, context.Key.ArrayIndexers)));

    /// <summary>
    /// Clear (set to null) a nested single-object property based on event.
    /// </summary>
    /// <param name="observable"><see cref="IObservable{T}"/> to work with.</param>
    /// <param name="nestedProperty">The property path to the nested object on the parent.</param>
    /// <returns>The observable for continuation.</returns>
    public static IObservable<ProjectionEventContext> ClearNested(
        this IObservable<ProjectionEventContext> observable,
        PropertyPath nestedProperty) =>
        observable.Do(ProjectionDispatch.Guard(_ => _.Changeset.ClearNested(nestedProperty, _.Key.ArrayIndexers)));

    /// <summary>
    /// Releases a stored join's current content and history using the schemas of the stored generations.
    /// </summary>
    /// <param name="event">The stored event with a subject.</param>
    /// <param name="eventCompliance">The compliance release service.</param>
    /// <param name="storedSchemas">The schemas of the stored generations.</param>
    /// <param name="fillRecordedDefaults">Whether to fill defaults in recorded original and revision content as well.</param>
    /// <returns>The released event.</returns>
    internal static async Task<AppendedEvent> ReleaseJoinEventWithHistory(
        AppendedEvent @event,
        IEventCompliance eventCompliance,
        IDictionary<EventType, EventTypeSchema> storedSchemas,
        bool fillRecordedDefaults = true)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var released = @event;
        if (storedSchemas.TryGetValue(@event.Context.EventType, out var schema))
        {
            released = StoredFutureReleaseScope.IsActive
                ? await eventCompliance.ReleaseReportingErasure(@event, schema.Schema)
                : await eventCompliance.Release(@event, schema.Schema);
        }

        if (@event.GenerationalContent.Count == 0 && @event.OriginalContent.Length == 0 && !@event.Revisions.Any())
        {
            return released;
        }

        released = fillRecordedDefaults
            ? await eventCompliance.ReleaseJoinHistory(released, storedSchemas)
            : await eventCompliance.ReleaseHistory(released, storedSchemas);
        return await ReleaseKeys.Complete(() => released);
    }

    static AppendedEvent ReleaseJoinEvent(
        AppendedEvent lastEvent,
        IEventCompliance? eventCompliance,
        JsonSchema? joinEventSchema,
        Func<AppendedEvent, Task<AppendedEvent>>? releasePinnedEvent,
        Func<AppendedEvent, Task<AppendedEvent>>? fillStoredEvent)
    {
#pragma warning disable CA2007
        if (releasePinnedEvent is not null)
        {
            return Task.Run(() => releasePinnedEvent(lastEvent)).GetAwaiter().GetResult();
        }

        if (eventCompliance is not null && joinEventSchema is not null)
        {
            // Compliance resolves current protection for the stored generation and fills defaults after release.
            if (lastEvent.Context.Subject?.IsSet == true)
            {
                return Task.Run(() => ReleaseJoinEventWithHistory(lastEvent, eventCompliance, joinEventSchema)).GetAwaiter().GetResult();
            }
        }

        return fillStoredEvent is null ? lastEvent : Task.Run(() => fillStoredEvent(lastEvent)).GetAwaiter().GetResult();
#pragma warning restore CA2007
    }

    static Task<AppendedEvent> ReleaseJoinEventWithHistory(AppendedEvent @event, IEventCompliance eventCompliance, JsonSchema schema) =>
        ReleaseJoinEventWithHistory(
            @event,
            eventCompliance,
            new Dictionary<EventType, EventTypeSchema>
            {
                [@event.Context.EventType] = new(@event.Context.EventType, EventTypeOwner.Client, EventTypeSource.Code, schema)
            },
            fillRecordedDefaults: false);

    static bool HasChild(ICollection<object> items, PropertyPath identifiedByProperty, object identifier) =>
        identifiedByProperty.IsSet && items.Contains(identifiedByProperty, identifier);

    static void ProjectToChild(
        ProjectionEventContext context,
        PropertyPath childrenProperty,
        PropertyPath identifiedByProperty,
        IEnumerable<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappers,
        ExpandoObject? childInitialState,
        ChildrenOrdering? ordering)
    {
        childrenProperty = ResolvedCollectionPath.ForChild(childrenProperty, context.Key.ArrayIndexers);
        if (!context.Key.ArrayIndexers.HasFor(childrenProperty))
        {
            return;
        }

        // The resolved key may target a collection deeper than this one (e.g. an event referenced at
        // multiple levels of a self-referential model that resolved to a nested node). In that case the
        // deeper-level projection applies it; applying here would wrongly mutate an ancestor node.
        if (KeyTargetsDeeperCollection(context.Key.ArrayIndexers, childrenProperty))
        {
            return;
        }

        var items = context.Changeset.InitialState.EnsureCollection<object>(childrenProperty, context.Key.ArrayIndexers);
        var childrenPropertyIndexer = context.Key.ArrayIndexers.GetFor(childrenProperty);
        if (!context.IsJoin && !HasChild(items, identifiedByProperty, childrenPropertyIndexer.Identifier))
        {
            // AddChild applies the property mappers itself - it has to, because the ChildAdded change it
            // records is what carries the new child's values all the way to the sink. Mapping again here
            // is invisible for a plain set (it writes the same value twice) but runs every accumulating
            // mapper a second time, so [AddFrom]/[SubtractFrom] on a child doubled on the very event that
            // created it (#3940).
            context.Changeset.AddChild<ExpandoObject>(
                childrenProperty,
                identifiedByProperty,
                childrenPropertyIndexer.Identifier,
                propertyMappers,
                context.Key.ArrayIndexers,
                childInitialState,
                ordering);
            return;
        }

        context.Changeset.SetProperties(propertyMappers, context.Key.ArrayIndexers);
    }

    static bool IsDeeperThan(IPropertyPathSegment[] indexerSegments, IPropertyPathSegment[] childSegments)
    {
        if (indexerSegments.Length <= childSegments.Length)
        {
            return false;
        }

        return !childSegments.Where((segment, index) => !Equals(indexerSegments[index].Value, segment.Value)).Any();
    }

    /// <summary>
    /// Determines whether the resolved key targets a collection strictly deeper than <paramref name="childrenProperty"/>,
    /// meaning a deeper-level projection is responsible for applying the change.
    /// </summary>
    /// <param name="arrayIndexers">The <see cref="ArrayIndexers"/> from the resolved key.</param>
    /// <param name="childrenProperty">The children property of the projection level being considered.</param>
    /// <returns>True if a deeper collection is targeted; otherwise false.</returns>
    static bool KeyTargetsDeeperCollection(ArrayIndexers arrayIndexers, PropertyPath childrenProperty)
    {
        var childSegments = childrenProperty.Segments.ToArray();
        return arrayIndexers.All
            .Select(_ => _.ArrayProperty.Segments.ToArray())
            .Any(indexerSegments => IsDeeperThan(indexerSegments, childSegments));
    }
}
