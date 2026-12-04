// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Represents an implementation of <see cref="IKeyResolvers"/>.
/// </summary>
/// <param name="logger">The logger.</param>
/// <param name="futuresMetrics">The futures metrics recorder.</param>
public partial class KeyResolvers(ILogger<KeyResolvers> logger, ProjectionFuturesMetrics? futuresMetrics) : IKeyResolvers
{
    static readonly TypeFormats _typeFormats = new();

    /// <summary>Initializes a new instance of the <see cref="KeyResolvers"/> class without kernel metrics.</summary>
    /// <param name="logger">The logger.</param>
    public KeyResolvers(ILogger<KeyResolvers> logger) : this(logger, null)
    {
    }

    /// <summary>
    /// Create a <see cref="KeyResolver"/> that provides the event source id from an event.
    /// </summary>
    /// <returns>A new <see cref="KeyResolver"/>.</returns>
    public KeyResolver FromEventSourceId =>
        PageKeyResolver.Pure(CreateKeyResolver(nameof(FromEventSourceId), (_, _, @event) =>
            Task.FromResult(KeyResolverResult.Resolved(new Key(EventValueProviders.EventSourceId(@event), ArrayIndexers.NoIndexers)))));

    /// <summary>
    /// Create a <see cref="KeyResolver"/> that provides a value from the event content.
    /// </summary>
    /// <param name="eventValueProvider">The actual <see cref="ValueProvider{T}"/> for resolving key.</param>
    /// <returns>A new <see cref="KeyResolver"/>.</returns>
    public KeyResolver FromEventValueProvider(ValueProvider<AppendedEvent> eventValueProvider) =>
        PageKeyResolver.Pure(CreateKeyResolver(nameof(FromEventValueProvider), (_, _, @event) =>
        {
            var key = eventValueProvider(@event);
            return Task.FromResult(KeyResolverResult.Resolved(new Key(key, ArrayIndexers.NoIndexers)));
        }));

    /// <inheritdoc/>
    public KeyResolver FromEventValueProviderWithFallbackToEventSourceId(ValueProvider<AppendedEvent> eventValueProvider) =>
        PageKeyResolver.Pure(CreateKeyResolver(nameof(FromEventValueProviderWithFallbackToEventSourceId), (_, _, @event) =>
        {
            var key = eventValueProvider(@event);
            var willUseFallback = key is null;
            logger.FromEventValueProviderWithFallback(key, willUseFallback);

            // If the value provider returns null (property not found in event), fall back to EventSourceId
            // This supports scenarios where an event is appended to the parent's EventSourceId
            // but doesn't contain the parent key in its content
            key ??= EventValueProviders.EventSourceId(@event);

            return Task.FromResult(KeyResolverResult.Resolved(new Key(key, ArrayIndexers.NoIndexers)));
        }));

    /// <summary>
    /// Create a <see cref="KeyResolver"/> that provides a key value which is a composite of a set of <see cref="ValueProvider{T}"/>.
    /// </summary>
    /// <param name="propertiesWithKeyValueProviders">Target property paths in key and resolvers to use for resolving.</param>
    /// <returns>A new <see cref="KeyResolver"/>.</returns>
    public KeyResolver Composite(IDictionary<PropertyPath, ValueProvider<AppendedEvent>> propertiesWithKeyValueProviders) =>
        PageKeyResolver.Pure(CreateKeyResolver(nameof(Composite), (_, _, @event) =>
        {
            var key = new ExpandoObject();
            foreach (var keyValue in propertiesWithKeyValueProviders)
            {
                var actualTarget =
                    key.EnsurePath(keyValue.Key, ArrayIndexers.NoIndexers) as IDictionary<string, object>;
                actualTarget[keyValue.Key.LastSegment.Value] = keyValue.Value(@event);
            }

            return Task.FromResult(KeyResolverResult.Resolved(new Key(key, ArrayIndexers.NoIndexers)));
        }));

    /// <inheritdoc/>
    public KeyResolver FlatComposite(IReadOnlyList<(string Property, ValueProvider<AppendedEvent> Provider)> parts) =>
        PageKeyResolver.Pure(CreateKeyResolver(nameof(FlatComposite), (_, _, @event) =>
        {
            var key = new ExpandoObject();
            var values = (IDictionary<string, object?>)key;
            foreach (var (property, provider) in parts)
            {
                var value = provider(@event) ?? throw new FlatCompositeKeyPartHasNoValue(property);
                values[property] = value switch
                {
                    string or bool or char or byte or sbyte or short or ushort or int or uint or long or ulong or
                    float or double or decimal or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan => value,
                    _ => throw new FlatCompositeKeyNotSupported($"Flat composite key part '{property}' must have a scalar value.")
                };
            }

            return Task.FromResult(KeyResolverResult.Resolved(new FlatCompositeKey(key, ArrayIndexers.NoIndexers)));
        }));

    /// <summary>
    /// Create a <see cref="KeyResolver"/> that provides a key value for a join relationship.
    /// </summary>
    /// <param name="projection"><see cref="IProjection"/> the join is for.</param>
    /// <param name="keyResolver"><see cref="KeyResolver"/> for resolving the key from the event.</param>
    /// <param name="identifiedByProperty">The <see cref="PropertyPath"/> for the identified by property in the join relationship. Used as the child property path when looking up the root key for root-level joins, and to build the array indexer when the projection is a child.</param>
    /// <param name="joinOnProperty">The <see cref="PropertyPath"/> of the property on the root read model that serves as the join target. Used when the projection has no parent.</param>
    /// <returns><see cref="KeyResolver"/> that will be used to resolve.</returns>
    public KeyResolver ForJoin(IProjection projection, KeyResolver keyResolver, PropertyPath identifiedByProperty, PropertyPath joinOnProperty) =>
        CreateKeyResolver(nameof(ForJoin), async (eventSequenceStorage, sink, @event) =>
        {
            var keyResult = await keyResolver(eventSequenceStorage, sink, @event);

            // If the key resolution was deferred, propagate the deferred result
            if (keyResult is DeferredKey deferred)
            {
                return deferred;
            }

            var resolvedKey = (keyResult as ResolvedKey)!;
            var key = resolvedKey.Key;

            if (!projection.HasParent)
            {
                var rootKeyResult = await sink.TryFindRootKeyByChildValue(joinOnProperty, key.Value!);
                if (rootKeyResult.TryGetValue(out var rootKey))
                {
                    return KeyResolverResult.Resolved(rootKey, key.Value);
                }

                return KeyResolverResult.Resolved(key with { ArrayIndexers = ArrayIndexers.NoIndexers });
            }

            var arrayIndexers = new List<ArrayIndexer>
            {
                new(projection.ChildrenPropertyPath, identifiedByProperty, key.Value!)
            };

            return KeyResolverResult.Resolved(key with { ArrayIndexers = new ArrayIndexers(arrayIndexers) });
        });

    /// <summary>
    /// Create a <see cref="KeyResolver"/> that provides a key value hierarchically upwards in Child->Parent relationships.
    /// </summary>
    /// <param name="projection"><see cref="IProjection"/> to start at.</param>
    /// <param name="keyResolver"><see cref="KeyResolver"/> to use for resolving the key for the incoming event.</param>
    /// <param name="parentKeyResolver">The property that represents the parent key.</param>
    /// <param name="identifiedByProperty">The property that identifies the key on the child object.</param>
    /// <param name="parentKeyIsConstant">Whether the parent key is a constant rather than a value derived from the event.</param>
    /// <returns>A new <see cref="KeyResolver"/>.</returns>
    public KeyResolver FromParentHierarchy(IProjection projection, KeyResolver keyResolver, KeyResolver parentKeyResolver, PropertyPath identifiedByProperty, bool parentKeyIsConstant = false) =>
        PageKeyResolver.Parent(
            CreateKeyResolver(nameof(FromParentHierarchy), WithParentHistoryBound(async (eventSequenceStorage, sink, @event) =>
    {
        logger.FromParentHierarchyEntry(@event.Context.EventType.Id.ToString(), @event.Context.EventSourceId.ToString(), @event.Context.SequenceNumber.Value);

        var parentKeyResult = await ResolveParentKey(parentKeyResolver, eventSequenceStorage, sink, @event);
        if (parentKeyResult is DeferredKey deferredParent)
        {
            return deferredParent;
        }

        var parentKey = (parentKeyResult as ResolvedKey)!.Key;
        logger.FromParentHierarchyStart(projection.Path, projection.HasParent, parentKey.Value);

        if (!projection.HasParent)
        {
            return KeyResolverResult.Resolved(parentKey with { ArrayIndexers = ArrayIndexers.NoIndexers });
        }

        var childKeyResult = await ResolveChildKey(keyResolver, eventSequenceStorage, sink, @event, projection.ChildrenPropertyPath, identifiedByProperty);
        if (childKeyResult is DeferredKey deferredChild)
        {
            return deferredChild;
        }

        var key = (childKeyResult as ResolvedKey)!.Key;

        // If the node identified by the child key was already created (by a different event known to this
        // projection, including its descendant collections' creators), resolve to that node's actual location
        // via its creation event. This routes keyed UPDATE events (e.g. a rename) to the existing node at
        // whatever depth it lives. Genuine creators are the earliest event for their id, so they find no earlier
        // sibling here and fall through to normal parent-based resolution.
        // Only relevant when the same event is also handled by a descendant (self-referential) child projection —
        // i.e. it can target a node at this level or deeper. For such events, resolve to the node's actual
        // location via its creation event so a keyed UPDATE reaches the existing node at whatever depth it lives.
        if (IsEventHandledByDescendantProjection(projection, @event.Context.EventType.Id))
        {
            var viaOwnCreationEvent = await TryResolveViaCreationEventSource(
                @event,
                CreationEventSourceOf(key),
                projection.EventTypes.Where(et => et.Id != @event.Context.EventType.Id),
                projection,
                eventSequenceStorage,
                sink,
                returnParentEvent: false);

            // Only take over when the node lives in a collection strictly deeper than this projection's own.
            if (viaOwnCreationEvent?.KeyResolverResult is ResolvedKey resolvedViaCreation &&
                TargetsDeeperCollectionThan(resolvedViaCreation.Key.ArrayIndexers, projection.ChildrenPropertyPath))
            {
                return viaOwnCreationEvent.KeyResolverResult;
            }
        }

        var parentProjection = projection.Parent!;

        // Any parent-based routing below needs an actual parent key value. When the configured parent key
        // expression resolves to nothing — the event does not carry the property named as the parent key —
        // fail with a descriptive exception instead of letting the event-sequence lookup throw a bare
        // ArgumentNullException from converting a null event source id.
        ThrowIfMissingParentKey(projection, parentKey, @event);

        // A keyed UPDATE to an already-projected child of the root carries the child's own key in the
        // event content. When the sink already holds that child under the document identified by the
        // resolved parent key, resolve the placement directly — no parent-event lookup, no creation-event
        // scan and no rejection guard on every subsequent event of the stream. The parent key must confirm
        // the located root: the same child key can exist under multiple roots, so the child key alone never
        // decides the placement. On any miss or mismatch — including when the current event IS the child's
        // creation event — fall through to the event-sequence strategies. A root-only sink hit cannot
        // identify a child's recursive depth, so recursive parents must use the event-sequence strategies.
        var childKeyValue = key.Value;
        if (CanResolveExistingChildBySink(parentProjection, childKeyValue, @event))
        {
            var childLocationPath = BuildFullParentChildPropertyPath(projection, identifiedByProperty);
            var existingChildRoot = await sink.TryFindRootKeyByChildValueInRoot(childLocationPath, childKeyValue, parentKey);
            if (existingChildRoot.TryGetValue(out var existingChildRootKey) &&
                Equals(existingChildRootKey.Value?.ToString(), parentKey.Value!.ToString()))
            {
                logger.FromParentHierarchyResolvedExistingChildBySink(childKeyValue, childLocationPath.Path, parentKey.Value);
                return KeyResolverResult.Resolved(parentKey with { ArrayIndexers = new ArrayIndexers([new ArrayIndexer(projection.ChildrenPropertyPath, identifiedByProperty, childKeyValue)]) });
            }
        }

        var parentEventTypeIds = parentProjection.OwnEventTypes.Select(_ => _.Id).ToArray();
        logger.FromParentHierarchyParentEventTypes(parentEventTypeIds.Length, string.Join(", ", (IEnumerable<EventTypeId>)parentEventTypeIds));

        // Two situations leave nothing to look up in the event sequence, and both resolve the placement
        // straight from the parent key.
        //
        // The parent carries no event types of its own: there is no parent event by construction.
        //
        // The parent key is a constant: it names the document outright, so no event's source will ever
        // equal it. Before this was accounted for, a parent that did carry its own event types sent the
        // constant into the parent-event search, where it could only miss - and the miss did not surface
        // as an error. Creation events still landed, because they create the child wherever they resolve,
        // while every later event for an existing child silently went nowhere. A counting read model with
        // a root total alongside a membership set kept its total accurate and quietly stopped applying
        // updates and removals to its children.
        if (parentEventTypeIds.Length == 0 || parentKeyIsConstant)
        {
            return KeyResolverResult.Resolved(parentKey with { ArrayIndexers = new ArrayIndexers([new ArrayIndexer(projection.ChildrenPropertyPath, identifiedByProperty, key.Value)]) });
        }

        var parentEventResult = await FindParentEvent(@event, parentKey, parentProjection, parentEventTypeIds, eventSequenceStorage, sink, projection, identifiedByProperty, key);
        if (parentEventResult.KeyResolverResult is not null)
        {
            return parentEventResult.KeyResolverResult;
        }

        var parentEvent = parentEventResult.ParentEvent!;
        logger.FromParentHierarchyFoundParentEvent(parentEvent.Context.EventType.Id.ToString());

        var resolvedParentKeyResult = await ResolveParentKeyFromEvent(parentProjection, parentEvent, eventSequenceStorage, sink);
        if (resolvedParentKeyResult is DeferredKey deferredParentResolution)
        {
            return deferredParentResolution;
        }

        var resolvedParentKey = (resolvedParentKeyResult as ResolvedKey)!.Key;
        parentKey = resolvedParentKey;

        var childrenPath = ResolvedCollectionPath.ForParent(projection, resolvedParentKey);
        var arrayIndexers = BuildArrayIndexers(resolvedParentKey, childrenPath, identifiedByProperty, key.Value);

        logger.FromParentHierarchyResult(parentKey.Value, arrayIndexers.Count);

        return KeyResolverResult.Resolved(parentKey with { ArrayIndexers = new ArrayIndexers(arrayIndexers) });
    })),
            projection,
            parentKeyResolver,
            parentKeyIsConstant);

    static PropertyPath? GetParentIdentifiedByProperty(IProjection projection)
    {
        // Get the identified by property from the projection
        // This is the property that identifies items in the children collection
        if (projection.IdentifiedByProperty.IsSet)
        {
            return projection.IdentifiedByProperty;
        }

        return null;
    }

    /// <summary>
    /// Gets the event source a key could name. A key built from several values has none of its own, so looking its text up as one can only miss.
    /// </summary>
    /// <param name="key">The key to get the event source for.</param>
    /// <returns>The event source text, or null when the key cannot name an event source.</returns>
    static string? CreationEventSourceOf(Key key) => key.Value is null or ExpandoObject ? null : key.Value.ToString();

    static bool CanResolveExistingChildBySink(IProjection parentProjection, [NotNullWhen(true)] object? childKeyValue, AppendedEvent @event) =>
        !parentProjection.HasParent &&
        !RecursiveChildProjections.Of(parentProjection).Any() &&
        childKeyValue is not null and not ExpandoObject &&
        childKeyValue.ToString() != @event.Context.EventSourceId.Value;

    static List<ArrayIndexer> BuildArrayIndexers(Key resolvedParentKey, PropertyPath childrenPropertyPath, PropertyPath identifiedByProperty, object? keyValue)
    {
        var arrayIndexers = resolvedParentKey.ArrayIndexers.All.ToList();
        arrayIndexers.Add(new ArrayIndexer(childrenPropertyPath, identifiedByProperty, keyValue!));
        return arrayIndexers;
    }

    static void ThrowIfMissingParentKey(IProjection projection, Key parentKey, AppendedEvent @event)
    {
        if (parentKey.Value is null)
        {
            throw new MissingParentKeyForChildEvent(projection, @event);
        }
    }

    static bool IsEventHandledByDescendantProjection(IProjection projection, EventTypeId eventTypeId)
        => projection.ChildProjections.Any(child =>
            child.OwnEventTypes.Any(et => et.Id == eventTypeId) ||
            IsEventHandledByDescendantProjection(child, eventTypeId));

    static bool TargetsDeeperCollectionThan(ArrayIndexers arrayIndexers, PropertyPath childrenPropertyPath)
    {
        var childSegments = childrenPropertyPath.Segments.ToArray();
        foreach (var indexerSegments in arrayIndexers.All.Select(indexer => indexer.ArrayProperty.Segments.ToArray()))
        {
            if (indexerSegments.Length <= childSegments.Length)
            {
                continue;
            }

            var isDescendant = true;
            for (var index = 0; index < childSegments.Length; index++)
            {
                if (!Equals(indexerSegments[index].Value, childSegments[index].Value))
                {
                    isDescendant = false;
                    break;
                }
            }

            if (isDescendant)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Builds the full property path from the root document to the identified-by property of
    /// <paramref name="projection"/>, walking up the parent chain to collect all intermediate
    /// array segment names.
    /// </summary>
    /// <param name="projection">The projection whose chain is walked to build the full path.</param>
    /// <param name="identifiedByProperty">The property that identifies items at the leaf level.</param>
    /// <remarks>
    /// For a 3-level hierarchy (Root → Feature → Slice), the Feature projection's
    /// <c language="csharp">ChildrenPropertyPath</c> is already relative to root (e.g. "features"), so the path
    /// is simply "features.id". For a 4-level hierarchy (Root → Feature → Slice → EventItem),
    /// the Slice projection's <c language="csharp">ChildrenPropertyPath</c> is "slices" (relative to Feature),
    /// not to root. Walking up the chain gives ["features", "slices"], yielding the correct
    /// MongoDB path "features.slices.id" for a flat document query.
    /// </remarks>
    static PropertyPath BuildFullParentChildPropertyPath(IProjection projection, PropertyPath identifiedByProperty)
    {
        var segments = new List<string>();
        var current = projection;
        while (current?.ChildrenPropertyPath.IsSet == true)
        {
            segments.Insert(0, current.ChildrenPropertyPath.Path);
            current = current.Parent;
        }

        segments.Add(identifiedByProperty.Path);
        return new PropertyPath(string.Join('.', segments));
    }

    static async Task<Option<Key>> FindParentRootInSink(Storage.Sinks.ISink sink, PropertyPath childIdentifierPath, object childKey, AppendedEvent @event)
    {
        var rootKey = new Key(@event.Context.EventSourceId.Value, ArrayIndexers.NoIndexers);
        var scoped = await sink.TryFindRootKeyByChildValueInRoot(childIdentifierPath, childKey, rootKey);

        // A matching root and child establish the event's root. A miss may instead be an event on a separate child stream.
        return scoped?.TryGetValue(out _) == true ? scoped : await sink.TryFindRootKeyByChildValue(childIdentifierPath, childKey);
    }

    async Task<KeyResolverResult> ResolveParentKey(
        KeyResolver parentKeyResolver,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink,
        AppendedEvent @event)
    {
        return await parentKeyResolver(eventSequenceStorage, sink, @event);
    }

    async Task<KeyResolverResult> ResolveChildKey(
        KeyResolver keyResolver,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink,
        AppendedEvent @event,
        PropertyPath childrenPropertyPath,
        PropertyPath identifiedByProperty)
    {
        var keyResult = await keyResolver(eventSequenceStorage, sink, @event);

        if (keyResult is not DeferredKey)
        {
            var key = (keyResult as ResolvedKey)!.Key;
            logger.FromParentHierarchyChildKey(key.Value, childrenPropertyPath, identifiedByProperty);
        }

        return keyResult;
    }

    async Task<ParentEventResult> FindParentEvent(
        AppendedEvent @event,
        Key parentKey,
        IProjection parentProjection,
        EventTypeId[] parentEventTypeIds,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink,
        IProjection projection,
        PropertyPath identifiedByProperty,
        Key childKey)
    {
        logger.FromParentHierarchyFindParentEventStart(@event.Context.EventType.Id.ToString(), @event.Context.EventSourceId.ToString(), parentKey.Value?.ToString() ?? "null");

        var eventTypeMatchesParent = parentEventTypeIds.Any(id => id == @event.Context.EventType.Id);
        if (eventTypeMatchesParent)
        {
            logger.FromParentHierarchyEventIsParentType(@event.Context.EventType.Id.ToString());

            // When the current event type is shared between parent and child projections
            // (self-referential hierarchy), the event may target a CHILD node rather than a
            // parent node. Try to resolve via the child's OWN creation event: if an earlier
            // creation event exists for this child's event source, this is an UPDATE to an
            // existing child — return the resolved key for that child.
            //
            // Only the child's-own-creation resolution is used here (not the parent-creation
            // fallback in TryResolveViaChildCreationEvent): for a flat projection that merely
            // shares the event type between the root (From) and its direct children (AddChild),
            // multiple children live under one event source and the child key is not itself an
            // event source, so this resolution finds nothing and falls through to "the event IS
            // the parent". Routing through the parent-creation fallback would instead anchor an
            // update of one child to the earliest sibling's creation event, nesting the update
            // under the wrong child.
            var viaChildCreation = await TryResolveViaCreationEventSource(
                @event,
                CreationEventSourceOf(childKey),
                projection.OwnEventTypes.Where(et => et.Id != @event.Context.EventType.Id),
                parentProjection,
                eventSequenceStorage,
                sink,
                returnParentEvent: false,
                requestingProjection: projection);

            return viaChildCreation ?? new ParentEventResult(@event, null);
        }

        logger.FromParentHierarchyLookupParentEvent(parentKey.Value?.ToString() ?? "null");

        // Try to find parent events and attempt to resolve each one
        // Continue trying if we encounter deferred resolutions
        var resolvedParentEvent = await TryResolveParentEventFromSequence(
            parentKey,
            parentProjection,
            eventSequenceStorage,
            sink);

        if (resolvedParentEvent.TryGetValue(out var parentEvent))
        {
            return new ParentEventResult(parentEvent, null);
        }

        logger.FromParentHierarchyNoParentEventFound(parentKey.Value?.ToString() ?? "null");

        // When the parent event cannot be found by the parent key (e.g., for nested events within
        // grandchild projections), resolve via the current projection's own creation event.
        // Example: Module -> FeatureItem (child) -> SliceItem (grandchild) -> [Nested Command]
        // CommandSetOnSlice is appended to SliceId and has no explicit parentKey, so it defaults
        // to the event source (SliceId). FeatureItem events use FeatureId — the lookup fails.
        // By finding SliceAddedToFeature (SliceItem's creation event) for SliceId, we obtain FeatureId
        // and can resolve the full parent hierarchy correctly.
        var childCreationResult = await TryResolveViaChildCreationEvent(
            @event,
            parentKey,
            childKey,
            parentProjection,
            projection,
            identifiedByProperty,
            eventSequenceStorage,
            sink);
        if (childCreationResult is not null)
        {
            return childCreationResult;
        }

        logger.FromParentHierarchyChildCreationKeyNotResolved(projection.Path, childKey.Value, @event.Context.EventType.Id.ToString(), @event.Context.SequenceNumber.Value);
        logger.FromParentHierarchyFallingBackToSink();

        return await TryFindParentByFallback(parentProjection, sink, projection, identifiedByProperty, parentKey, @event, childKey);
    }

    async Task<ParentEventResult?> TryResolveViaChildCreationEvent(
        AppendedEvent @event,
        Key parentKey,
        Key childKey,
        IProjection parentProjection,
        IProjection projection,
        PropertyPath identifiedByProperty,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink)
    {
        var childCreationResult = await TryResolveViaCreationEventSource(
            @event,
            CreationEventSourceOf(childKey),
            projection.OwnEventTypes.Where(et => et.Id != @event.Context.EventType.Id),
            parentProjection,
            eventSequenceStorage,
            sink,
            returnParentEvent: false,
            requestingProjection: projection);

        if (childCreationResult?.KeyResolverResult is ResolvedKey resolvedCreationKey)
        {
            var resolvedKey = resolvedCreationKey.Key;
            var childrenPath = ResolvedCollectionPath.ForChild(
                ResolvedCollectionPath.ForParent(projection, resolvedKey), resolvedKey.ArrayIndexers);
            if (resolvedKey.ArrayIndexers.HasFor(childrenPath))
            {
                return childCreationResult;
            }

            var childArrayIndexers = new ArrayIndexers(BuildArrayIndexers(resolvedKey, childrenPath, identifiedByProperty, childKey.Value));

            return new ParentEventResult(null, KeyResolverResult.Resolved(resolvedKey with { ArrayIndexers = childArrayIndexers }));
        }

        if (Equals(parentKey.Value, childKey.Value))
        {
            return null;
        }

        var parentCreationEvent = await TryGetCreationEventSource(
            @event,
            CreationEventSourceOf(parentKey),
            projection.OwnEventTypes,
            projection,
            eventSequenceStorage);
        if (parentCreationEvent is null)
        {
            return null;
        }

        var projectionEventType = projection.EventTypes.FirstOrDefault(et => et.Id == parentCreationEvent.Context.EventType.Id);
        if (projectionEventType == default)
        {
            return null;
        }

        var projectionResolver = projection.GetKeyResolverFor(projectionEventType);
        if (projection.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            parentCreationEvent = await projection.ReleaseEvent(projectionEventType, parentCreationEvent);
        }

        parentCreationEvent = projection.ForProjection(parentCreationEvent);

        var resolvedProjectionResult = await projectionResolver(eventSequenceStorage, sink, parentCreationEvent);
        if (resolvedProjectionResult is not ResolvedKey resolvedProjectionKey)
        {
            return null;
        }

        var resolvedChildrenPath = ResolvedCollectionPath.ForChild(
            ResolvedCollectionPath.ForParent(projection, resolvedProjectionKey.Key), resolvedProjectionKey.Key.ArrayIndexers);
        var arrayIndexers = BuildArrayIndexers(resolvedProjectionKey.Key, resolvedChildrenPath, identifiedByProperty, childKey.Value);
        return new ParentEventResult(
            null,
            KeyResolverResult.Resolved(resolvedProjectionKey.Key with { ArrayIndexers = new ArrayIndexers(arrayIndexers) }));
    }

    async Task<ParentEventResult?> TryResolveViaCreationEventSource(
        AppendedEvent @event,
        string? eventSourceId,
        IEnumerable<EventType> candidateEventTypes,
        IProjection resolverProjection,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink,
        bool returnParentEvent,
        IProjection? requestingProjection = null)
    {
        var projection = requestingProjection ?? resolverProjection;
        var creationEvent = await TryGetCreationEventSource(@event, eventSourceId, candidateEventTypes, projection, eventSequenceStorage);
        if (creationEvent is null)
        {
            return null;
        }

        if (creationEvent.Context.SequenceNumber == @event.Context.SequenceNumber)
        {
            // The current event is itself the earliest candidate creation event — the normal outcome when
            // resolving a creation event. Nothing earlier exists to anchor to; not an anomaly.
            logger.FromParentHierarchyCurrentEventIsEarliestCreationEvent(@event.Context.SequenceNumber.Value);
            return null;
        }

        if (creationEvent.Context.SequenceNumber > @event.Context.SequenceNumber)
        {
            RecordRejectedCreationCandidate(projection, @event, creationEvent.Context.SequenceNumber);
            return null;
        }

        var resolverEventType = resolverProjection.EventTypes.FirstOrDefault(et => et.Id == creationEvent.Context.EventType.Id);
        if (resolverEventType == default)
        {
            return null;
        }

        if (returnParentEvent)
        {
            return new ParentEventResult(creationEvent, null);
        }

        var resolver = resolverProjection.GetKeyResolverFor(resolverEventType);
        if (resolverProjection.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            creationEvent = await resolverProjection.ReleaseEvent(resolverEventType, creationEvent);
        }

        creationEvent = resolverProjection.ForProjection(creationEvent);

        var resolvedResult = await resolver(eventSequenceStorage, sink, creationEvent);
        if (resolvedResult is not ResolvedKey resolvedKey)
        {
            return null;
        }

        logger.FromParentHierarchyResolvedViaChildCreationEvent(
            creationEvent.Context.EventType.Id.ToString(),
            resolvedKey.Key.Value?.ToString() ?? "null");

        return new ParentEventResult(null, KeyResolverResult.Resolved(resolvedKey.Key));
    }

    async Task<AppendedEvent?> TryGetCreationEventSource(
        AppendedEvent @event,
        string? eventSourceId,
        IEnumerable<EventType> candidateEventTypes,
        IProjection projection,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage)
    {
        if (string.IsNullOrEmpty(eventSourceId))
        {
            return null;
        }

        var creationEventTypes = candidateEventTypes
            .Select(et => new EventType(et.Id, EventTypeGeneration.First))
            .Distinct()
            .ToArray();

        if (creationEventTypes.Length == 0)
        {
            return null;
        }

        logger.FromParentHierarchyAttemptingViaChildCreationEvent(eventSourceId);

        var headSequenceNumber = await eventSequenceStorage.GetHeadSequenceNumber(creationEventTypes, eventSourceId);
        if (headSequenceNumber == EventSequenceNumber.Unavailable)
        {
            return null;
        }

        if (headSequenceNumber == @event.Context.SequenceNumber)
        {
            // The current event is itself the earliest candidate creation event — the normal outcome when
            // resolving a creation event. Nothing earlier exists to anchor to; not an anomaly.
            logger.FromParentHierarchyCurrentEventIsEarliestCreationEvent(@event.Context.SequenceNumber.Value);
            return null;
        }

        if (headSequenceNumber > @event.Context.SequenceNumber)
        {
            RecordRejectedCreationCandidate(projection, @event, headSequenceNumber);
            return null;
        }

        // The head is the earliest matching event of this source, so it is the creation event itself. Read exactly
        // that position rather than scanning (and converting) a window of the source's history for its first entry.
        var cursor = await eventSequenceStorage.GetRange(headSequenceNumber, headSequenceNumber, eventSourceId, creationEventTypes);
        while (await cursor.MoveNext())
        {
            var creationEvent = cursor.Current.FirstOrDefault();
            if (creationEvent is not null)
            {
                return creationEvent;
            }
        }

        return null;
    }

    void RecordRejectedCreationCandidate(IProjection projection, AppendedEvent @event, EventSequenceNumber creationSequenceNumber)
    {
        var context = @event.Context;
        var attempt = ParentKeyResolutionScope.AttemptKind;
        logger.FromParentHierarchyChildCreationEventLaterThanCurrent(
            creationSequenceNumber.Value,
            context.SequenceNumber.Value,
            context.EventStore.Value,
            context.Namespace.Value,
            projection.Path?.Value,
            context.EventType.Id.Value,
            attempt);
        futuresMetrics?.RejectedCandidate(new ProjectionFuturesKey(projection.Identifier, context.EventStore, context.Namespace), attempt);
    }

    async Task<ParentEventResult> TryFindParentByFallback(
        IProjection parentProjection,
        Storage.Sinks.ISink sink,
        IProjection projection,
        PropertyPath identifiedByProperty,
        Key parentKey,
        AppendedEvent @event,
        Key childKey)
    {
        logger.FromParentHierarchyTryFindByFallbackStart(parentProjection.Path, parentKey.Value?.ToString() ?? "null");

        // Prefer the root key. A hub ID from a separate child stream falls through to the child lookup on a miss.
        if (!parentProjection.HasParent && !parentProjection.ChildrenPropertyPath.IsSet && await sink.FindOrDefault(parentKey) is not null)
        {
            var arrayIndexers = new ArrayIndexers([new ArrayIndexer(projection.ChildrenPropertyPath, identifiedByProperty, childKey.Value)]);
            return new ParentEventResult(null, KeyResolverResult.Resolved(parentKey with { ArrayIndexers = arrayIndexers }));
        }

        var parentIdentifiedByProperty = GetParentIdentifiedByProperty(parentProjection);
        if (parentIdentifiedByProperty is null)
        {
            logger.FromParentHierarchyNoParentIdentifiedBy(parentProjection.Path);
            var deferredFuture = CreateDeferredFutureObject(projection, @event, parentProjection.ChildrenPropertyPath, identifiedByProperty, PropertyPath.Root, parentKey);
            return new ParentEventResult(null, KeyResolverResult.Deferred(deferredFuture));
        }

        // Build the full path from root to the parent's identified-by property.
        // For a 3-level hierarchy (Root → Feature → Slice), the parent's ChildrenPropertyPath
        // is already relative to root (e.g. "features"), so "features.id" is correct.
        // For a 4-level hierarchy (Root → Feature → Slice → EventItem), the parent (Slice) has
        // ChildrenPropertyPath = "slices" which is relative to Feature, not to root. We need
        // "features.slices.id" — so we must walk up the hierarchy to collect all segments.
        // For a 2-level hierarchy (Root → Hub) where the parent is the root (ChildrenPropertyPath
        // not set), the child's ChildrenPropertyPath ("hubs") provides the collection prefix, giving
        // "hubs.id" so the sink can locate the root document containing the matching hub.
        var childPropertyPath = BuildFullParentChildPropertyPath(parentProjection, parentIdentifiedByProperty);
        if (!parentProjection.ChildrenPropertyPath.IsSet && projection.ChildrenPropertyPath.IsSet)
        {
            childPropertyPath = new PropertyPath($"{projection.ChildrenPropertyPath}.{childPropertyPath}");
        }
        logger.FromParentHierarchyLookupBySink(childPropertyPath.Path, parentKey.Value?.ToString() ?? "null");

        logger.FromParentHierarchySinkQuery(childPropertyPath.Path, parentKey.Value?.ToString() ?? "null");
        var optionalRootKey = await FindParentRootInSink(sink, childPropertyPath, parentKey.Value!, @event);
        if (optionalRootKey.TryGetValue(out var rootKey))
        {
            logger.FromParentHierarchyFoundRootKeyBySink(rootKey.Value?.ToString() ?? "null");

            var hierarchyResult = await ResolveParentHierarchyFromSink(
                parentProjection,
                rootKey,
                sink,
                parentKey.Value!,
                projection.ChildrenPropertyPath,
                identifiedByProperty,
                childKey.Value);

            return new ParentEventResult(null, KeyResolverResult.Resolved(hierarchyResult));
        }

        logger.FromParentHierarchySinkDidNotFindRoot(childPropertyPath.Path, parentKey.Value?.ToString() ?? "null");

        // All resolution strategies failed — the parent does not yet exist in the event log or sink.
        // This is a normal out-of-order scenario: the child event arrived before its parent was created.
        // Create a deferred future so the event is re-processed once the parent materializes.
        var parentIdentifierForFuture = parentProjection.HasParent
            ? parentProjection.IdentifiedByProperty
            : projection.IdentifiedByProperty;

        var future = CreateDeferredFutureObject(
            projection,
            @event,
            parentProjection.ChildrenPropertyPath,
            identifiedByProperty,
            parentIdentifierForFuture,
            parentKey) with
        {
            CanonicalParentKey = ProjectionFutureParentKey.Canonical(
                parentKey,
                parentProjection.ChildrenPropertyPath,
                parentProjection.ChildrenPropertyPath + parentIdentifiedByProperty,
                projection.ReadModel,
                _typeFormats)
        };

        return new ParentEventResult(null, KeyResolverResult.Deferred(future));
    }

    ProjectionFuture CreateDeferredFutureObject(
        IProjection projection,
        AppendedEvent @event,
        PropertyPath parentChildrenPropertyPath,
        PropertyPath identifiedByProperty,
        PropertyPath parentIdentifiedByProperty,
        Key parentKey)
    {
        logger.FromParentHierarchyCreatingFuture(projection.Path, parentKey.Value?.ToString() ?? "null");

        var futureId = ProjectionFutureId.New();

        return new ProjectionFuture(
            futureId,
            projection.Identifier,
            @event,
            parentChildrenPropertyPath,
            projection.ChildrenPropertyPath,
            identifiedByProperty,
            parentIdentifiedByProperty,
            parentKey,
            DateTimeOffset.UtcNow);
    }

    async Task<KeyResolverResult> ResolveParentKeyFromEvent(
        IProjection projection,
        AppendedEvent parentEvent,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink)
    {
        var parentProjection = RecursiveChildProjections.OwnerOf(projection, parentEvent.Context.EventType.Id);
        var eventType = parentProjection.EventTypes.First(eventType => eventType.Id == parentEvent.Context.EventType.Id);
        var keyResolverForEventType = parentProjection.GetKeyResolverFor(eventType);
        if (parentProjection.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            parentEvent = await parentProjection.ReleaseEvent(eventType, parentEvent);
        }

        parentEvent = parentProjection.ForProjection(parentEvent);

        return await keyResolverForEventType(eventSequenceStorage, sink, parentEvent);
    }

    async Task<Key> ResolveParentHierarchyFromSink(
        IProjection projection,
        Key currentKey,
        Storage.Sinks.ISink sink,
        object intermediateKeyValue,
        PropertyPath leafChildrenProperty,
        PropertyPath leafIdentifiedByProperty,
        object leafKeyValue)
    {
        logger.ResolveParentHierarchyFromSinkStart(currentKey.Value, intermediateKeyValue, leafChildrenProperty.Path, leafIdentifiedByProperty.Path, leafKeyValue);

        // Build indexers from root down to leaf
        var arrayIndexers = new List<ArrayIndexer>();

        // Recursively walk up to collect all parent levels
        await CollectParentIndexers(projection, currentKey, sink, arrayIndexers, intermediateKeyValue);

        // Add the final leaf indexer
        arrayIndexers.Add(new ArrayIndexer(leafChildrenProperty, leafIdentifiedByProperty, leafKeyValue));

        logger.ResolveParentHierarchyFromSinkResult(arrayIndexers.Count, currentKey.Value);

        return currentKey with { ArrayIndexers = new ArrayIndexers(arrayIndexers) };
    }

    async Task CollectParentIndexers(
        IProjection projection,
        Key currentKey,
        Storage.Sinks.ISink sink,
        List<ArrayIndexer> indexers,
        object childKeyValue)
    {
        logger.CollectParentIndexersStart(projection.Path, currentKey.Value, childKeyValue);
        logger.CollectParentIndexersProjectionInfo(projection.HasParent, projection.Parent?.ChildrenPropertyPath.IsSet ?? false);

        // If this projection has a parent and is itself a nested child
        if (projection.HasParent && projection.Parent!.ChildrenPropertyPath.IsSet)
        {
            var parentProjection = projection.Parent!;
            var parentIdentifiedByProperty = GetParentIdentifiedByProperty(parentProjection);

            if (parentIdentifiedByProperty is not null)
            {
                // Use the full path from root to avoid missing intermediate array segments
                // when the parent is itself nested more than one level below root.
                var childPropertyPath = BuildFullParentChildPropertyPath(parentProjection, parentIdentifiedByProperty);
                logger.CollectParentIndexersLookup(childPropertyPath.Path, childKeyValue);

                var optionalRootKey = await sink.TryFindRootKeyByChildValue(childPropertyPath, childKeyValue);

                if (optionalRootKey.TryGetValue(out var rootKey))
                {
                    logger.CollectParentIndexersFoundRoot(rootKey.Value);

                    // Recursively collect parent's indexers first (to maintain root-to-leaf order)
                    await CollectParentIndexers(parentProjection, rootKey, sink, indexers, currentKey.Value!);
                }
                else
                {
                    logger.CollectParentIndexersNoRootFound();
                }
            }
        }

        // Add this level's indexer after collecting parents (maintains root-to-leaf order)
        if (projection.ChildrenPropertyPath.IsSet)
        {
            var identifiedBy = projection.IdentifiedByProperty;
            if (identifiedBy.IsSet)
            {
                logger.CollectParentIndexersAddingIndexer(projection.ChildrenPropertyPath.Path, identifiedBy.Path, childKeyValue);
                indexers.Add(new ArrayIndexer(projection.ChildrenPropertyPath, identifiedBy, childKeyValue));
            }
        }

        logger.CollectParentIndexersCompleted(indexers.Count);
    }

    KeyResolver CreateKeyResolver(string keyResolverName, KeyResolver keyResolver) => async (eventSequenceStorage, sink, @event) =>
    {
        try
        {
            logger.ResolvingKey(keyResolverName);
            return await keyResolver(eventSequenceStorage, sink, @event);
        }
        catch (Exception ex)
        {
            logger.ErrorResolving(ex, keyResolverName);
            throw;
        }
    };

    sealed record ParentEventResult(AppendedEvent? ParentEvent, KeyResolverResult? KeyResolverResult);
}
