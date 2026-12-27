// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Replaying;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Generations.Enablement;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.Providers;
using Orleans.Utilities;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="EngineProjection"/>.
/// </summary>
/// <param name="projectionDefinitionComparer"><see cref="IProjectionDefinitionComparer"/> for comparing projection definitions.</param>
/// <param name="projectionFactory"><see cref="IProjectionFactory"/> for creating projections.</param>
/// <param name="objectComparer"><see cref="IObjectComparer"/> for comparing objects.</param>
/// <param name="storage"><see cref="IStorage"/> for persisting projection state.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for accessing Chronicle configuration.</param>
/// <param name="logger">Logger for logging.</param>
/// <param name="announcedReadModels">The <see cref="IAnnouncedReadModels"/> telling when the read model's definition changed; what was compiled is kept when omitted.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Projections)]
public class Projection(
    IProjectionDefinitionComparer projectionDefinitionComparer,
    IProjectionFactory projectionFactory,
    IObjectComparer objectComparer,
    IStorage storage,
    IOptions<ChronicleOptions> options,
    ILogger<Projection> logger,
    IAnnouncedReadModels? announcedReadModels = null) : Grain<ProjectionDefinition>, IProjection
{
    /// <summary>
    /// How many times the grain checks that the observer re-subscribed before it falls back to a recommendation (about 1.5 minutes).
    /// </summary>
    const int MaxReplayAttempts = 20;

    static readonly TimeSpan _initialReplayBackoff = TimeSpan.FromMilliseconds(250);
    static readonly TimeSpan _maxReplayBackoff = TimeSpan.FromSeconds(5);

    readonly ObserverManager<INotifyProjectionDefinitionsChanged> _definitionObservers = new(TimeSpan.FromDays(365 * 4), logger);
    readonly Dictionary<EventStoreNamespaceName, EngineProjection> _projectionsByNamespace = new();

    /// <summary>
    /// Namespaces whose projection moved to another event sequence and has not started its rebuild yet. A later edit on the new
    /// sequence sees no move of its own, so the requirement is carried here until a replay starts or a recommendation is stored.
    /// </summary>
    readonly HashSet<EventStoreNamespaceName> _rebuildsForSequenceMove = [];
    string _identifierPropertyName = "id";
    long _definitionEvolution;
    long _comparedAnnouncement;

    /// <inheritdoc/>
    public async Task SetDefinition(ProjectionDefinition definition)
    {
        if (ProjectionVersions.IsOlder(definition.Version, State.Version))
        {
            logger.IgnoringOlderDefinition(definition.Identifier, definition.Version!, State.Version!);
            return;
        }

        ProjectionGenerationDeliveryValidation.Validate(definition);
        var key = ProjectionKey.Parse(this.GetPrimaryKeyString());
        logger.SettingDefinition(key.ProjectionId);
        var previousDefinition = State;

        // A stale manager or another silo may still hold a legacy snapshot after this grain upgraded.
        // Never let its unknown defaults replace rules already supplied by a lossless registration.
        definition = ProjectionDefinitionNormalization.PreserveKnownStorageFields(definition, previousDefinition);
        var compareResult = await projectionDefinitionComparer.Compare(key, previousDefinition, definition);

        await WriteDefinition(definition, previousDefinition);

        // Cache the identifier property name from the read model schema
        _identifierPropertyName = await IdentifierPropertyNameFor(storage.GetEventStore(key.EventStore), State.ReadModel);

        var storageUpgraded = previousDefinition.HasLegacyStorageFields && !definition.HasLegacyStorageFields;

        // First writes, including re-writes after removal, must also reach subscribers that activated early.
        if (compareResult != ProjectionDefinitionCompareResult.Same || storageUpgraded)
        {
            _projectionsByNamespace.Clear();
            await _definitionObservers.Notify(notifier => notifier.OnProjectionDefinitionsChanged(definition));
        }

        if (compareResult == ProjectionDefinitionCompareResult.Different)
        {
            var evolution = ++_definitionEvolution;
            logger.ProjectionHasChanged(key.ProjectionId);
            var namespaceNames = (await GrainFactory.GetGrain<INamespaces>(key.EventStore).GetAll()).ToList();

            await EvolveForAllNamespaces(key, namespaceNames, previousDefinition, definition, evolution);
        }
    }

    /// <inheritdoc/>
    public Task<ProjectionDefinition> GetDefinition() => Task.FromResult(State);

    /// <inheritdoc/>
    public async Task Remove()
    {
        _projectionsByNamespace.Clear();
        await ClearStateAsync();
        DeactivateOnIdle();
    }

    /// <inheritdoc/>
    public Task SubscribeDefinitionsChanged(INotifyProjectionDefinitionsChanged subscriber)
    {
        _definitionObservers.Subscribe(subscriber, subscriber);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task UnsubscribeDefinitionsChanged(INotifyProjectionDefinitionsChanged subscriber)
    {
        _definitionObservers.Unsubscribe(subscriber);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventType>> GetEventTypes()
    {
        var projection = await GetOrCreateProjectionForNamespace(EventStoreNamespaceName.Default);
        return projection.EventTypes;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventType>> GetEventTypesForPreview(ReadModelDefinition readModelDefinition)
    {
        var projection = await GetOrCreateProjectionForNamespaceWithReadModel(EventStoreNamespaceName.Default, readModelDefinition);
        return projection.EventTypes;
    }

    /// <inheritdoc/>
    public Task<ExpandoObject> ProcessForSingleReadModel(EventStoreNamespaceName eventStoreNamespace, ExpandoObject initialState, IEnumerable<AppendedEvent> events) =>
        DiscardingTheEngineOnFailure(eventStoreNamespace, () => ProjectForSingleReadModel(eventStoreNamespace, initialState, events));

    /// <inheritdoc/>
    public Task<SingleReadModelProjectionState> FoldForSingleReadModel(EventStoreNamespaceName eventStoreNamespace, SingleReadModelProjectionState initialState, IEnumerable<AppendedEvent> events) =>
        DiscardingTheEngineOnFailure(eventStoreNamespace, () => FoldSingleReadModel(eventStoreNamespace, initialState, events));

    /// <inheritdoc/>
    public Task<IEnumerable<ExpandoObject>> Process(EventStoreNamespaceName eventStoreNamespace, IEnumerable<AppendedEvent> events) =>
        DiscardingTheEngineOnFailure(eventStoreNamespace, () => Project(eventStoreNamespace, events));

    /// <inheritdoc/>
    public async Task<IEnumerable<AppendedEvent>> GetEventsForKey(EventStoreNamespaceName eventStoreNamespace, ReadModelKey key, IEnumerable<AppendedEvent> events)
    {
        var projectionKey = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventSequenceStorage = storage
            .GetEventStore(projectionKey.EventStore)
            .GetNamespace(eventStoreNamespace)
            .GetEventSequence(State.EventSequenceId);
        var projection = await GetOrCreateProjectionForNamespace(eventStoreNamespace);

        var stored = events.ToArray();
        var released = projection.ForProjection(await projection.ReleaseToPins(stored));
        var wanted = key.Value;
        var result = new List<AppendedEvent>();

        for (var index = 0; index < released.Length; index++)
        {
            var @event = released[index];
            var keyResolver = projection.GetKeyResolverFor(@event.Context.EventType);
            var keyResult = await keyResolver(eventSequenceStorage, NullSink.Instance, @event);

            // A deferred key cannot be resolved without the state the projection is building, so it
            // cannot be attributed to an instance here.
            if (keyResult is not ResolvedKey resolved)
            {
                continue;
            }

            if (string.Equals(FlatCompositeKeyState.Text(resolved.Key), wanted, StringComparison.Ordinal))
            {
                result.Add(stored[index]);
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ExpandoObject>> ProcessForPreview(EventStoreNamespaceName eventStoreNamespace, IEnumerable<AppendedEvent> events, ReadModelDefinition readModelDefinition)
    {
        var projectionKey = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventSequenceStorage = storage.GetEventStore(projectionKey.EventStore).GetNamespace(eventStoreNamespace).GetEventSequence(State.EventSequenceId);
        var projection = await GetOrCreateProjectionForNamespaceWithReadModel(eventStoreNamespace, readModelDefinition);

        // Determine the identifier property name from the schema
        var schemaProperties = readModelDefinition.GetSchemaForLatestGeneration().Properties;
        var identifierPropertyName = !schemaProperties.ContainsKey("_id") && schemaProperties.ContainsKey("id") ? "id" : "_id";

        var sink = await ProjectInMemory(projection, eventSequenceStorage, events);
        return [.. sink.ReadModels.Where(readModel => ProjectionInitialization.IsChildOnly(projection) || !ReadModelInitialization.IsUninitialized(readModel.State)).Select(readModel => WithIdentifier(readModel, identifierPropertyName))];
    }

    static bool SuppressesDirectRootUpdate(Change[] changes) =>
        changes.OfType<Joined>().Any(joined => joined.ArrayIndexers.IsEmpty) &&
        !changes.OfType<Joined>().Any(joined => joined.HasKeyedFrom) &&
        !changes.Any(change => change is ChildAdded or ChildRemoved);

    static bool CreatesInstance(EngineProjection projection, ProjectionEventContext context) =>
        projection.Accepts(context.Event.Context.EventType) && context.CreatesInstance;

    /// <summary>
    /// Drops the initialization marker from the changes: it is bookkeeping, and on its own it must not bring an instance into existence.
    /// </summary>
    /// <param name="changes">The changes recorded for the event.</param>
    /// <returns>The changes without any that only record the marker.</returns>
    static Change[] WithoutInitializationMarker(Change[] changes)
    {
        var remaining = changes.Where(change => change is not PropertiesChanged<ExpandoObject> properties ||
            !properties.Differences.All(difference => difference.PropertyPath == WellKnownProperties.ReadModelInstanceInitialized));
        return [.. remaining];
    }

    static bool ShouldMaterializeReadModel(
        bool isMaterialized,
        Key key,
        Change[] changes,
        bool createsInstance)
    {
        if (changes.Any(change => change is Removed))
        {
            return false;
        }

        if (isMaterialized)
        {
            return true;
        }

        // The materializing pipeline writes the instance for an event that creates it even when the event changes
        // nothing, so an event without properties still brings its read model into existence.
        if (changes.Length == 0)
        {
            return createsInstance;
        }

        var hasDirectKeyScopedChanges = changes.Any(change =>
            change is PropertiesChanged<ExpandoObject> or ChildAdded or ChildRemoved);
        var hasConstructiveChanges = changes.Any(change =>
            change is ChildAdded or ChildRemoved);
        var hasJoined = changes.Any(change => change is Joined or ChildRemovedFromAll);
        var onlyPropertyUpdatesAlongsideJoin = hasJoined && hasDirectKeyScopedChanges && !hasConstructiveChanges;
        var isRootLevelJoin = hasJoined && !key.ArrayIndexers.All.Any();

        return !onlyPropertyUpdatesAlongsideJoin && !isRootLevelJoin;
    }

    static void PrepareSingleReadModelSink(PreviewSink sink, Key key, AppendedEvent @event, SingleReadModelProjectionState state)
    {
        // SetInitialState may fill a placeholder's missing properties in place. Keep that working
        // state separate: only its recorded changes reach the instance, just as in a materialized sink.
        if (state.Exists)
        {
            var workingState = state.Model.Clone();
            ((IDictionary<string, object?>)workingState)[WellKnownProperties.ReadModelInstanceInitialized] = state.IsInitialized;
            sink.Set(FlatCompositeKeyState.Text(key), workingState, @event.Context.SequenceNumber);
        }
        else
        {
            sink.Remove(FlatCompositeKeyState.Text(key));
        }
    }

    static void SeedAtCreation(EngineProjection projection, ProjectionEventContext context)
    {
        if (!context.IsUpdateOnly && context.NeedsInitialState && !context.Changeset.HasJoined())
        {
            context.Changeset.AddPropertiesFrom(projection.InitialModelState, projection.GetChildrenPropertyPaths());
        }
    }

    static void SeedFlatCompositeKey(ProjectionEventContext context, ExpandoObject state)
    {
        if (context.Key is FlatCompositeKey flatKey)
        {
            FlatCompositeKeyState.Seed(context.Changeset, state, flatKey);
        }
    }

    static void VerifyFlatCompositeKey(ProjectionEventContext context)
    {
        if (context.Key is FlatCompositeKey flatKey && !context.IsDeferred && !context.IsUnresolvable)
        {
            FlatCompositeKeyState.Verify(context.Changeset, flatKey);
        }
    }

    static ExpandoObject WithIdentifier(PreviewReadModel readModel, string identifierPropertyName)
    {
        // A read model identified by a flat composite key has its parts as properties and no single identifier.
        if (!CompositeKeyEncoding.IsEncoded(readModel.KeyValue))
        {
            ((IDictionary<string, object?>)readModel.State)[identifierPropertyName] = readModel.KeyValue;
        }

        return readModel.State;
    }

    static TimeSpan ReplayRetryDelay(int attempt) =>
        TimeSpan.FromMilliseconds(Math.Min(_maxReplayBackoff.TotalMilliseconds, _initialReplayBackoff.TotalMilliseconds * Math.Pow(2, attempt)));

    // Check for 'Id' first (PascalCase), then 'id' (camelCase)
    static string IdentifierPropertyNameIn(ReadModelDefinition readModelDefinition) =>
        readModelDefinition.GetSchemaForLatestGeneration().Properties.ContainsKey("Id") ? "Id" : "id";

    async Task<ExpandoObject> ProjectForSingleReadModel(EventStoreNamespaceName eventStoreNamespace, ExpandoObject initialState, IEnumerable<AppendedEvent> events)
    {
        var projectionKey = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventStoreNamespaceStorage = storage.GetEventStore(projectionKey.EventStore).GetNamespace(eventStoreNamespace);
        var eventSequenceStorage = eventStoreNamespaceStorage.GetEventSequence(State.EventSequenceId);
        var projection = await GetOrCreateProjectionForNamespace(eventStoreNamespace);
        if (projection.OperationTypes.Values.Any(operation => operation.HasFlag(ProjectionOperationType.UpdateOnly)))
        {
            var properties = (IDictionary<string, object?>)initialState;

            // Only an explicit false marks a placeholder; existing state without the marker is initialized, as in the sinks.
            var isInitialized = properties.Count > 0 &&
                !(properties.TryGetValue(WellKnownProperties.ReadModelInstanceInitialized, out var initialized) && initialized is false);
            var folded = await FoldSingleReadModel(eventStoreNamespace, new(initialState, properties.Count > 0, isInitialized), events);
            if (folded.Exists)
            {
                // Snapshot callers carry only the returned expando forward between groups of events.
                var model = folded.Model.Clone();
                ((IDictionary<string, object?>)model)[WellKnownProperties.ReadModelInstanceInitialized] = folded.IsInitialized;
                return model;
            }

            return folded.Model;
        }

        events = projection.ForProjection(await projection.ReleaseToPins(events));
        var state = initialState;
        Key? lastKey = null;
        var hasReadModel = ((IDictionary<string, object?>)state).Count > 0;

        foreach (var @event in events)
        {
            var changeset = new Changeset<AppendedEvent, ExpandoObject>(objectComparer, @event, state);
            var keyResolver = projection.GetKeyResolverFor(@event.Context.EventType);
            var keyResult = await keyResolver(eventSequenceStorage, NullSink.Instance, @event);

            // Skip events without a key, and deferred keys: they need parent data that's not yet available
            if (keyResult is not ResolvedKey resolved)
            {
                continue;
            }

            var key = resolved.Key;
            var operationType = projection.GetOperationTypeFor(@event.Context.EventType);
            var context = new ProjectionEventContext(
                key,
                @event,
                changeset,
                operationType,
                false);

            SeedFlatCompositeKey(context, state);

            await HandleEventFor(projection, context, NullSink.Instance, eventSequenceStorage);

            var shouldMaterialize = ShouldMaterializeReadModel(hasReadModel, key, [.. changeset.Changes], CreatesInstance(projection, context));
            if (changeset.HasBeenRemoved())
            {
                state = new ExpandoObject();
                lastKey = null;
            }
            else if (shouldMaterialize)
            {
                if (key is FlatCompositeKey flatKey)
                {
                    FlatCompositeKeyState.Verify(changeset, flatKey);
                }

                if (changeset.HasChanges)
                {
                    state = InMemoryChanges.Apply(key, changeset.Changes, state);
                }

                ReadModelSubjects.TrackChanges(state, changeset.Changes, @event);
                lastKey = key;
            }

            hasReadModel = shouldMaterialize;
        }

        // Inject id property into the read model before returning
        if (hasReadModel && lastKey is not null and not FlatCompositeKey)
        {
            var stateDict = (IDictionary<string, object?>)state;
            stateDict[_identifierPropertyName] = lastKey.Value.ToString();
        }

        return state;
    }

    async Task<SingleReadModelProjectionState> FoldSingleReadModel(EventStoreNamespaceName eventStoreNamespace, SingleReadModelProjectionState initialState, IEnumerable<AppendedEvent> events)
    {
        var projectionKey = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventSequenceStorage = storage.GetEventStore(projectionKey.EventStore).GetNamespace(eventStoreNamespace).GetEventSequence(State.EventSequenceId);
        var projection = await GetOrCreateProjectionForNamespace(eventStoreNamespace);
        events = projection.ForProjection(await projection.ReleaseToPins(events));
        var sink = new PreviewSink(projection.IdentifiedByProperty ?? new PropertyPath(_identifierPropertyName));
        var initialize = new SetInitialState(sink, NullLogger<SetInitialState>.Instance);
        var result = initialState.Exists ? initialState with { Model = initialState.Model.Clone() } : SingleReadModelProjectionState.Empty;

        foreach (var @event in events)
        {
            var keySink = new FoldParentHistorySink(eventSequenceStorage);
            var keyResult = await projection.GetKeyResolverFor(@event.Context.EventType)(eventSequenceStorage, keySink, @event);
            if (keyResult is not ResolvedKey resolved)
            {
                continue;
            }

            var key = resolved.Key;

            PrepareSingleReadModelSink(sink, key, @event, result);
            var changeset = new Changeset<AppendedEvent, ExpandoObject>(objectComparer, @event, result.Model);
            var context = new ProjectionEventContext(key, @event, changeset, projection.GetOperationTypeFor(@event.Context.EventType), false);
            context = await initialize.Perform(projection, context);
            if (context.IsUnresolvable)
            {
                continue;
            }

            await HandleEventFor(projection, context, keySink, eventSequenceStorage);
            SeedAtCreation(projection, context);
            VerifyFlatCompositeKey(context);
            result = ApplySingleReadModelChanges(projection, context, result);
        }

        return result;
    }

    SingleReadModelProjectionState ApplySingleReadModelChanges(EngineProjection projection, ProjectionEventContext context, SingleReadModelProjectionState state)
    {
        var changeset = context.Changeset;
        if (changeset.HasBeenRemoved())
        {
            return SingleReadModelProjectionState.Empty;
        }

        if (!ShouldMaterializeReadModel(state.Exists, context.Key, [.. changeset.Changes], CreatesInstance(projection, context)))
        {
            return state;
        }

        var model = InMemoryChanges.Apply(context.Key, changeset.Changes, state.Model);
        if (context.Key is not FlatCompositeKey)
        {
            ((IDictionary<string, object?>)model)[_identifierPropertyName] = context.Key.Value.ToString();
        }

        ReadModelSubjects.TrackChanges(model, changeset.Changes, context.Event);
        var isInitialized = state.IsInitialized || CreatesInstance(projection, context) ||
            ProjectionInitialization.CanInitializeFromChildren(projection, context);
        return new(model, true, isInitialized);
    }

    async Task<IEnumerable<ExpandoObject>> Project(EventStoreNamespaceName eventStoreNamespace, IEnumerable<AppendedEvent> events)
    {
        var projectionKey = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventSequenceStorage = storage.GetEventStore(projectionKey.EventStore).GetNamespace(eventStoreNamespace).GetEventSequence(State.EventSequenceId);
        var projection = await GetOrCreateProjectionForNamespace(eventStoreNamespace);

        var sink = await ProjectInMemory(projection, eventSequenceStorage, events);

        // Set the last handled event sequence number to mirror what the sink writes
        return [.. sink.ReadModels.Where(readModel => ProjectionInitialization.IsChildOnly(projection) || !ReadModelInitialization.IsUninitialized(readModel.State)).Select(readModel =>
        {
            var state = WithIdentifier(readModel, _identifierPropertyName);
            ((IDictionary<string, object?>)state)[WellKnownProperties.LastHandledEventSequenceNumber] = (ulong)readModel.LastHandledEventSequenceNumber;
            return state;
        })];
    }

    /// <summary>
    /// Projects events into read models held in memory, in the order the events happened.
    /// </summary>
    /// <remarks>
    /// Keys resolve against the read models built so far, the way they resolve against the sink of a saved projection,
    /// so a join event reaches the read models holding the child it refers to and a keyed update finds the child it
    /// updates.
    /// </remarks>
    /// <param name="projection">The projection to project with.</param>
    /// <param name="eventSequenceStorage">The storage of the event sequence the events come from.</param>
    /// <param name="events">The events to project.</param>
    /// <returns>The <see cref="PreviewSink"/> holding the read models built.</returns>
    async Task<PreviewSink> ProjectInMemory(EngineProjection projection, IEventSequenceStorage eventSequenceStorage, IEnumerable<AppendedEvent> events)
    {
        events = projection.ForProjection(await projection.ReleaseToPins(events));
        var sink = new PreviewSink(projection.IdentifiedByProperty ?? new PropertyPath(_identifierPropertyName));
        var initialize = new SetInitialState(sink, NullLogger<SetInitialState>.Instance);
        var projectionEvents = new InMemoryProjectionEvents(
            projection,
            eventSequenceStorage,
            sink,
            (key, @event) => ProjectInMemory(projection, eventSequenceStorage, sink, initialize, key, @event));
        foreach (var @event in events)
        {
            await projectionEvents.Project(@event);
        }

        return sink;
    }

    async Task ProjectInMemory(EngineProjection projection, IEventSequenceStorage eventSequenceStorage, PreviewSink sink, SetInitialState initialize, ResolvedKey resolvedKey, AppendedEvent @event)
    {
        var key = resolvedKey.Key;
        var keyValue = FlatCompositeKeyState.Text(key);
        var initialState = sink.GetInitialState(key);
        if (key is FlatCompositeKey) initialState = initialState.Clone();
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(objectComparer, @event, initialState);
        var context = new ProjectionEventContext(key, @event, changeset, projection.GetOperationTypeFor(@event.Context.EventType), false, resolvedKey.JoinKey);

        context = await initialize.Perform(projection, context);
        if (context.IsUnresolvable)
        {
            return;
        }

        await HandleEventFor(projection, context, sink, eventSequenceStorage);
        SeedAtCreation(projection, context);
        VerifyFlatCompositeKey(context);

        if (changeset.HasBeenRemoved())
        {
            sink.Remove(keyValue);
            return;
        }

        var originalChanges = changeset.Changes.ToArray();
        var appliedJoins = sink.ApplyJoinsOnRoots(originalChanges, @event)
            .Concat(sink.ApplyJoinsOnChildren(originalChanges, @event)).ToArray();
        var hasReadModel = sink.TryGet(keyValue, out var state);
        if (!ShouldMaterializeReadModel(hasReadModel, key, WithoutInitializationMarker(originalChanges), CreatesInstance(projection, context)) || SuppressesDirectRootUpdate(originalChanges))
        {
            return;
        }

        var changes = originalChanges.Where(change => !appliedJoins.Any(joined => ReferenceEquals(joined, change))).ToArray();
        if (changes.Length > 0 || (!hasReadModel && CreatesInstance(projection, context)))
        {
            state = InMemoryChanges.Apply(key, changes, state);
            sink.Set(keyValue, state, @event.Context.SequenceNumber);
        }

        ReadModelSubjects.TrackChanges(state, changes, @event);
    }

    async Task HandleEventFor(EngineProjection projection, ProjectionEventContext context, ISink sink, IEventSequenceStorage eventSequenceStorage)
    {
        context = context with { Key = InMemoryChildKeys.Bind(context.Key, context.Changeset.InitialState) };
        if (projection.Accepts(context.Event.Context.EventType))
        {
            projection.OnNext(context);
        }

        foreach (var child in projection.ChildProjections)
        {
            // For child projections, resolve the child key (which includes ArrayIndexers for the
            // children property path). Without this, the child projection's Project subscriber
            // returns early because context.Key.ArrayIndexers.HasFor(childrenProperty) is false.
            if (child.Accepts(context.Event.Context.EventType))
            {
                var childKeyResolver = child.GetKeyResolverFor(context.Event.Context.EventType);
                var childKeyResult = await childKeyResolver(eventSequenceStorage, sink, context.Event);
                if (childKeyResult is ResolvedKey childResolvedKey)
                {
                    var childContext = context with
                    {
                        Key = childResolvedKey.Key,
                        OperationType = child.GetOperationTypeFor(context.Event.Context.EventType)
                    };
                    await HandleEventFor(child, childContext, sink, eventSequenceStorage);
                    continue;
                }
            }

            await HandleEventFor(child, context, sink, eventSequenceStorage);
        }
    }

    /// <summary>
    /// Runs projection work, discarding the namespace's projection engine when it fails.
    /// </summary>
    /// <remarks>
    /// The engine is cached and shared by every projection this grain does for the namespace, and it dispatches
    /// events through Rx subscriptions that dispose themselves when a handler throws. An engine that has thrown
    /// once therefore keeps running but projects nothing through the subscription that threw - every later read
    /// of every instance comes back without a read model, and nothing reports it (Cratis/Chronicle#4337). The
    /// failing call still fails; the next one starts from a fresh engine.
    /// </remarks>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="eventStoreNamespace">The namespace the work projects for.</param>
    /// <param name="work">The work.</param>
    /// <returns>The result of the work.</returns>
    async Task<TResult> DiscardingTheEngineOnFailure<TResult>(EventStoreNamespaceName eventStoreNamespace, Func<Task<TResult>> work)
    {
        try
        {
            return await work();
        }
        catch (Exception exception)
        {
            logger.DiscardingFailedProjectionEngine(ProjectionKey.Parse(this.GetPrimaryKeyString()).ProjectionId, eventStoreNamespace, exception);
            if (_projectionsByNamespace.Remove(eventStoreNamespace, out var engine) && engine is IDisposable disposable)
            {
                disposable.Dispose();
            }

            throw;
        }
    }

    async Task<EngineProjection> GetOrCreateProjectionForNamespace(EventStoreNamespaceName eventStoreNamespace)
    {
        EnsureSupportedDefinition();
        FollowAnnouncedReadModel();
        if (!_projectionsByNamespace.TryGetValue(eventStoreNamespace, out var projection))
        {
            var key = ProjectionKey.Parse(this.GetPrimaryKeyString());

            if (State.ReadModel is null)
            {
                throw new ProjectionDefinitionNotSet(key);
            }

            var readModelKey = new ReadModelGrainKey(State.ReadModel, key.EventStore);
            var readModel = GrainFactory.GetGrain<IReadModel>(readModelKey);
            var readModelDefinition = await readModel.GetDefinition();

            // Reads use the projection's own generation delivery, just like its observer. The compiled plan is shared with every namespace.
            projection = await projectionFactory.Create(key.EventStore, eventStoreNamespace, DefinitionForReads(), readModelDefinition);
            _projectionsByNamespace[eventStoreNamespace] = projection;
        }

        return projection;
    }

    /// <summary>
    /// Drops what was compiled for a former definition of the read model when this server was told about another one. Compared
    /// once per announcement, so a read neither asks the read model grain nor compares schemas while nothing is announced.
    /// </summary>
    void FollowAnnouncedReadModel()
    {
        if (announcedReadModels is null || State.ReadModel is null) return;

        var key = ProjectionKey.Parse(this.GetPrimaryKeyString());
        if (!announcedReadModels.TryGet(key.EventStore, State.ReadModel, out var announcement, out var definition)) return;
        if (announcement == _comparedAnnouncement) return;

        if (_projectionsByNamespace.Values.Any(_ => !ReadModels.ReadModelDefinitions.AreEqual(_.ReadModel, definition)))
        {
            _projectionsByNamespace.Clear();
        }

        _identifierPropertyName = IdentifierPropertyNameIn(definition);
        _comparedAnnouncement = announcement;
    }

    async Task<EngineProjection> GetOrCreateProjectionForNamespaceWithReadModel(EventStoreNamespaceName eventStoreNamespace, ReadModelDefinition readModelDefinition)
    {
        EnsureSupportedDefinition();

        // For preview with provided read model, always create a fresh projection (don't cache)
        var key = ProjectionKey.Parse(this.GetPrimaryKeyString());
        var eventStoreStorage = storage.GetEventStore(key.EventStore);
        var eventTypeSchemas = await eventStoreStorage.EventTypes.GetLatestForAllEventTypes();

        return await projectionFactory.Create(key.EventStore, eventStoreNamespace, DefinitionForReads(), readModelDefinition, eventTypeSchemas);
    }

    void EnsureSupportedDefinition()
    {
        if (State.UsesUnsupportedEventSequence()) throw new InvalidOperationException("Projection does not accept the system event sequence.");
    }

    ProjectionDefinition DefinitionForReads() => State.SubscribesToAllEvents
        ? State with { GenerationDelivery = EventGenerationDelivery.Compatibility }
        : State;

    async Task EvolveForAllNamespaces(
        ProjectionKey key,
        IEnumerable<EventStoreNamespaceName> namespaces,
        ProjectionDefinition previousDefinition,
        ProjectionDefinition currentDefinition,
        long evolution)
    {
        var namespacePlans = new List<(EventStoreNamespaceName Namespace, DefinitionEvolutionPlan Plan)>();
        var addedEventTypes = ProjectionReplayRecommendationEvaluator.GetAddedEventTypesIfOnlyEventTypesChanged(
            previousDefinition,
            currentDefinition,
            objectComparer);

        // A move to another sequence (own inbox to the event log) carries a position numbered in the old sequence;
        // only a rebuild from the start of the new one is correct, whatever the policy.
        if (previousDefinition.EventSequenceId != currentDefinition.EventSequenceId)
        {
            _rebuildsForSequenceMove.UnionWith(namespaces);
        }

        foreach (var @namespace in namespaces)
        {
            var plan = DefinitionEvolutionPlan.FullReplay;
            if (addedEventTypes.Length > 0 && !_rebuildsForSequenceMove.Contains(@namespace))
            {
                var eventSequence = storage.GetEventStore(key.EventStore).GetNamespace(@namespace).GetEventSequence(currentDefinition.EventSequenceId);

                // Historical writes into the live container can be rejected by its watermark or applied twice.
                // Definition evolution must rebuild the projection instead of replaying selected mappings in place.
                plan = await DefinitionEvolutionPlan.ForAddedEventTypes(
                    eventSequence,
                    addedEventTypes,
                    canReplayPerEventSource: false);
            }
            namespacePlans.Add((@namespace, plan));
        }

        var policy = options.Value.Observers.DefinitionEvolution;
        var changeId = DefinitionChangeIdentity.For(currentDefinition);
        var initializationProgress = namespacePlans.Exists(_ => _.Plan.Operation == DefinitionEvolutionOperation.FullReplay)
            ? await storage.GetEventStore(key.EventStore).GenerationInitialization.GetProgress()
            : GenerationInitializationProgress.NotStarted;
        foreach (var (@namespace, plan) in namespacePlans)
        {
            var sequenceChanged = _rebuildsForSequenceMove.Contains(@namespace);
            switch (plan.Operation)
            {
                case DefinitionEvolutionOperation.NoAction:
                    logger.ProjectionEvolutionNeedsNoAction(key.ProjectionId, @namespace);
                    break;
                case DefinitionEvolutionOperation.FullReplay when (sequenceChanged || policy.Allows(plan.Operation)) && currentDefinition.Scope != ProjectionScope.Global && initializationProgress == GenerationInitializationProgress.NotStarted:
                    this.ScheduleInSeparateTurn(() => ReplayProjectionWhenSubscribed(key, @namespace, changeId, evolution, 0));
                    break;
                case DefinitionEvolutionOperation.FullReplay when (sequenceChanged || policy.Allows(plan.Operation)) && currentDefinition.Scope != ProjectionScope.Global:
                    await AddReplayRecommendation(key, @namespace, currentDefinition, changeId, GenerationInitializationReplayNotSupported.StartRefusedReason);
                    _rebuildsForSequenceMove.Remove(@namespace);
                    break;
                default:
                    await AddReplayRecommendation(key, @namespace, currentDefinition, changeId);
                    _rebuildsForSequenceMove.Remove(@namespace);
                    break;
            }
        }
    }

    async Task ReplayProjectionWhenSubscribed(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        string changeId,
        long evolution,
        int attempt)
    {
        // A newer evolution supersedes this replay even if it returns to the same structure.
        if (_definitionEvolution != evolution)
        {
            logger.DefinitionChangeSuperseded(key.ProjectionId, @namespace);
            return;
        }

        var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(key.ProjectionId, key.EventStore, @namespace, State.EventSequenceId));

        // The replay job reads the event types the observer is subscribed with. The manager re-subscribes only after
        // SetDefinition has returned, so the observer checks, in its own turn, that it is subscribed for this definition
        // before it starts the replay for this change. Compared by id: the observer is subscribed with the
        // delivery-specific generations of the registered definition, while this grain's projection always resolves
        // compatibility generations.
        DefinitionChangeReplay result;
        try
        {
            var eventTypeIds = State.SubscribesToAllEvents
                ? []
                : (await GetOrCreateProjectionForNamespace(@namespace)).EventTypes.Select(_ => _.Id).ToArray();
            result = await observer.ReplayForDefinitionChange(new(changeId, eventTypeIds, State.SubscribesToAllEvents, State.GenerationDelivery));
        }
        catch (Exception exception)
        {
            // An exception thrown from a timer callback is swallowed by Orleans, so the replay would be lost silently.
            if (attempt < MaxReplayAttempts)
            {
                logger.RetryingReplayAfterFailure(key.ProjectionId, key.EventStore, @namespace, exception);
                this.ScheduleInSeparateTurn(
                    () => ReplayProjectionWhenSubscribed(key, @namespace, changeId, evolution, attempt + 1),
                    ReplayRetryDelay(attempt));
                return;
            }

            await AddReplayRecommendationFromDefinition(key, @namespace, State, changeId, exception);
            _rebuildsForSequenceMove.Remove(@namespace);
            return;
        }

        switch (result.Outcome)
        {
            case DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch:
                if (attempt < MaxReplayAttempts)
                {
                    this.ScheduleInSeparateTurn(
                        () => ReplayProjectionWhenSubscribed(key, @namespace, changeId, evolution, attempt + 1),
                        ReplayRetryDelay(attempt));
                    return;
                }

                logger.ObserverNeverResubscribed(key.ProjectionId, @namespace);
                await AddReplayRecommendationAfterSubscriptionTimeout(key, @namespace, State, changeId);
                break;
            case DefinitionChangeReplayOutcome.ReplacingEarlierReplay:
                if (attempt < MaxReplayAttempts)
                {
                    // The earlier replay ends its read model context when it is removed, so the new one waits for it.
                    this.ScheduleInSeparateTurn(
                        () => ReplayProjectionWhenSubscribed(key, @namespace, changeId, evolution, attempt + 1),
                        ReplayRetryDelay(attempt));
                    return;
                }

                await AddReplayRecommendation(key, @namespace, State, changeId);
                break;
            case DefinitionChangeReplayOutcome.Refused:
                await AddReplayRecommendation(key, @namespace, State, changeId, GenerationInitializationReplayNotSupported.StartRefusedReason);
                break;
            case DefinitionChangeReplayOutcome.NotReplayable:
                logger.DefinitionChangeReplayNotReplayable(key.ProjectionId, @namespace);
                break;
            default:
                logger.AutoReplayingProjection(key.ProjectionId, @namespace);
                break;
        }

        // Retries return above, so this outcome is final for the change: a replay runs, or the recommendation it leaves
        // carries the rebuild. A failed recommendation write also skips this removal by throwing.
        _rebuildsForSequenceMove.Remove(@namespace);
    }

    async Task AddReplayRecommendationFromDefinition(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        ProjectionDefinition currentDefinition,
        string changeId,
        Exception cause)
    {
        // Built from the committed definition alone: the read model storage lookup is what the failed attempt may have hit.
        try
        {
            logger.ReplayFailedRecommending(key.ProjectionId, key.EventStore, @namespace, cause);
            var recommendationsManager = GrainFactory.GetGrain<IRecommendationsManager>(0, new RecommendationsManagerKey(key.EventStore, @namespace));
            await recommendationsManager.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
                "Projection definition has changed.",
                new()
                {
                    ObserverId = key.ProjectionId,
                    ObserverKey = new(key.ProjectionId, key.EventStore, @namespace, currentDefinition.EventSequenceId),
                    ChangeId = changeId,
                    Reasons = [new ProjectionDefinitionChangedReplayCandidateReason()]
                });
        }
        catch (Exception exception)
        {
            logger.FailedToCompleteReplayRecommendation(key.ProjectionId, key.EventStore, @namespace, exception);
            throw;
        }
    }

    async Task AddReplayRecommendationAfterSubscriptionTimeout(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        ProjectionDefinition currentDefinition,
        string changeId)
    {
        try
        {
            var readModelDefinition = await GetReadModelForReplayRecommendation(key, @namespace, currentDefinition.ReadModel);
            await AddReplayRecommendation(key, @namespace, currentDefinition, changeId, readModelDefinition, refusal: null);
        }
        catch (Exception exception)
        {
            logger.FailedToCompleteReplayRecommendation(key.ProjectionId, key.EventStore, @namespace, exception);
            throw;
        }
    }

    async Task WriteDefinition(ProjectionDefinition definition, ProjectionDefinition previousDefinition)
    {
        State = definition;
        try
        {
            await WriteStateAsync();
        }
        catch (Exception)
        {
            await RestoreDefinitionAfterFailedWrite(previousDefinition);
            throw;
        }
    }

    async Task RestoreDefinitionAfterFailedWrite(ProjectionDefinition previousDefinition)
    {
        State = previousDefinition;
        try
        {
            // The save may have committed before reporting failure. Reload before the next comparison.
            await ReadStateAsync();
        }
        catch (Exception)
        {
            // Keep the original write error, but let a fresh activation reload the definition.
            DeactivateOnIdle();
        }
    }

    async Task<string> IdentifierPropertyNameFor(IEventStoreStorage eventStore, ReadModelIdentifier readModel)
    {
        var readModelDefinition = await eventStore.ReadModels.FindOrDefault(readModel);

        // Storage may match identifiers with its collation; only an exact identifier match counts.
        if (readModelDefinition is null || readModelDefinition.Identifier != readModel)
        {
            return "id";
        }

        return IdentifierPropertyNameIn(readModelDefinition);
    }

    async Task<ReadModelDefinition> GetReadModelForReplayRecommendation(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        ReadModelIdentifier readModel)
    {
        var readModelDefinitions = storage.GetEventStore(key.EventStore).ReadModels;
        try
        {
            return await readModelDefinitions.Get(readModel);
        }
        catch (TimeoutException exception)
        {
            logger.RetryingReplayRecommendationReadModelLookup(key.ProjectionId, key.EventStore, @namespace, exception);
            return await readModelDefinitions.Get(readModel);
        }
    }

    async Task AddReplayRecommendation(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        ProjectionDefinition currentDefinition,
        string changeId,
        string? refusal = null)
    {
        var readModelDefinitions = storage.GetEventStore(key.EventStore).ReadModels;
        var readModelDefinition = await readModelDefinitions.Get(currentDefinition.ReadModel);
        await AddReplayRecommendation(key, @namespace, currentDefinition, changeId, readModelDefinition, refusal);
    }

    async Task AddReplayRecommendation(
        ProjectionKey key,
        EventStoreNamespaceName @namespace,
        ProjectionDefinition currentDefinition,
        string changeId,
        ReadModelDefinition readModelDefinition,
        string? refusal)
    {
        var readModelMigrationRecommendation = ProjectionReplayRecommendationEvaluator.GetReadModelMigrationRecommendation(readModelDefinition);

        (string Description, ReplayCandidateReason Reason) replayRecommendation = readModelMigrationRecommendation switch
        {
            _ when currentDefinition.Scope == ProjectionScope.Global => (
                GlobalProjectionReplay.RefusalReason,
                new ProjectionDefinitionChangedReplayCandidateReason()),
            _ when refusal is not null => (
                refusal,
                new ProjectionDefinitionChangedReplayCandidateReason()),
            ProjectionReadModelMigrationRecommendation.UpdateAvailable => (
                "Projection definition has changed. Update available.",
                new ProjectionUpdateAvailableReplayCandidateReason()),
            ProjectionReadModelMigrationRecommendation.SelectiveReplayAvailable => (
                "Projection definition has changed. Selective replay available.",
                new ProjectionSelectiveReplayAvailableReplayCandidateReason()),
            _ => (
                "Projection definition has changed.",
                new ProjectionDefinitionChangedReplayCandidateReason())
        };

        var recommendationsManager = GrainFactory.GetGrain<IRecommendationsManager>(0, new RecommendationsManagerKey(key.EventStore, @namespace));
        await recommendationsManager.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
            replayRecommendation.Description,
            new()
            {
                ObserverId = key.ProjectionId,
                ObserverKey = new(key.ProjectionId, key.EventStore, @namespace, State.EventSequenceId),
                ChangeId = changeId,
                Reasons = [replayRecommendation.Reason]
            });
    }
}
