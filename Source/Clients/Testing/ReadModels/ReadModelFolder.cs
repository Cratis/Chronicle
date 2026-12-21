// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Identities;
using Cratis.Chronicle.Testing.Events;
using Cratis.Chronicle.Testing.EventSequences;
using Cratis.Json;
using Cratis.Serialization;
using FrameworkNullLoggerFactory = Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Folds scenario events using the same projection and reducer processors for scenarios and observations.
/// </summary>
internal static class ReadModelFolder
{
    /// <summary>
    /// Rebuilds a collection, reducing each event source separately.
    /// </summary>
    /// <typeparam name="TReadModel">The read model type.</typeparam>
    /// <param name="store">The store supplying discovered artifacts.</param>
    /// <param name="events">The ordered log snapshot.</param>
    /// <param name="useOriginalContexts">Whether the events belong to this store's log.</param>
    /// <param name="readModelType">Optional runtime type when folding through the non-generic read-model surface.</param>
    /// <returns>The rebuilt instances indexed by their materialized keys.</returns>
    public static async Task<IReadOnlyDictionary<EventSourceId, TReadModel>> Fold<TReadModel>(EventStoreForTesting store, IEnumerable<AppendedEvent> events, bool useOriginalContexts, Type? readModelType = null)
        where TReadModel : class
    {
        var fold = CreateFold<TReadModel>(store, readModelType ?? typeof(TReadModel));
        var appended = events.ToArray();
        if (fold.ReducerType is not null)
        {
            return await ReduceEventSources(fold, appended, useOriginalContexts);
        }

        var (_, projected) = await fold.Process(appended.Select(ToInput), OriginalContexts(appended, useOriginalContexts));
        return projected;
    }

    /// <summary>
    /// Rebuilds a collection for the runtime type accepted by IReadModels.
    /// </summary>
    /// <param name="store">The owning store.</param>
    /// <param name="readModelType">The read model type.</param>
    /// <param name="events">The ordered log snapshot.</param>
    /// <returns>The instances indexed by their materialized keys.</returns>
    internal static Task<IReadOnlyDictionary<EventSourceId, object>> Fold(EventStoreForTesting store, Type readModelType, IEnumerable<AppendedEvent> events) =>
        Fold<object>(store, events, true, readModelType);

    /// <summary>
    /// Folds synthetic events without constructing a store or starting a kernel.
    /// </summary>
    /// <typeparam name="TReadModel">The model to build.</typeparam>
    /// <param name="eventSourceId">The common source for the input events.</param>
    /// <param name="events">The ordered input events.</param>
    /// <returns>The resulting model, or null when no instance remains.</returns>
    /// <exception cref="NoReadModelHandlerFound">The model has no discovered reducer or projection.</exception>
    internal static async Task<TReadModel?> Fold<TReadModel>(EventSourceId eventSourceId, object[] events)
        where TReadModel : class
    {
        using var artifacts = new LocalArtifacts();
        var readModelType = typeof(TReadModel);
        var reducerType = artifacts.Provider.Reducers.FirstOrDefault(type =>
            type.IsAssignableTo(typeof(IReducerFor<TReadModel>)) || (type == readModelType && ReducerCatalog.IsSelfReducer(type)));
        if (reducerType is not null)
        {
            return await artifacts.Reduce<TReadModel>(reducerType, eventSourceId, null, events);
        }

        var builder = new ReadModelProjectionDefinition(artifacts.Provider, artifacts.NamingPolicy, artifacts.EventTypes, () => artifacts.Activator, Globals.JsonSerializerOptions);
        var fluent = artifacts.Catalog.GetFluentProjections(artifacts.Provider).FirstOrDefault(artifact => artifact.ReadModelType == readModelType);
        if (fluent is null && !readModelType.HasModelBoundProjectionAttributes())
        {
            throw new NoReadModelHandlerFound(readModelType);
        }

        var definition = fluent is not null
            ? builder.BuildFluentProjectionDefinition(fluent.ProjectionType, readModelType)
            : artifacts.Catalog.GetScenarioModelBoundProjection(readModelType, () => builder.BuildModelBoundDefinition(readModelType));

        using var schemas = new SeededEventTypesStorage();
        var discoveredSchemas = new DiscoveredEventTypesStorage(schemas, () => artifacts.EventTypes);
        await TestingEventTypes.Seed(discoveredSchemas, artifacts.EventTypes, artifacts.Schemas, artifacts.EventTypes.PreparedMigrators, artifacts.Catalog);
        var sequence = new EventSequenceStorage(new(artifacts.StoreName.Value), new(EventStoreForTesting.DefaultNamespaceName), ReadModelEvents.SequenceId, new IdentityStorage());
        var serializer = new EventSerializer(artifacts.Provider, artifacts.Activator, artifacts.EventTypes, Globals.JsonSerializerOptions);
        var prepared = await ReadModelEvents.PrepareForSequence(artifacts.EventTypes, serializer, discoveredSchemas, sequence, events.Select(@event => (eventSourceId, @event)).ToArray());
        return await ProjectionReadModelProcessor.Process<TReadModel>(definition, prepared, sequence, discoveredSchemas, artifacts.Schemas, artifacts.StoreName);
    }

    /// <summary>
    /// Invokes the nominated reducer against ordered CLR input without a store.
    /// </summary>
    /// <typeparam name="TReducer">The reducer declaration.</typeparam>
    /// <typeparam name="TReadModel">The model being reduced.</typeparam>
    /// <param name="initial">The starting state.</param>
    /// <param name="events">The ordered input events.</param>
    /// <returns>The final state, or null after deletion.</returns>
    internal static async Task<TReadModel?> Reduce<TReducer, TReadModel>(TReadModel? initial, object[] events)
        where TReadModel : class
    {
        using var artifacts = new LocalArtifacts();
        return await artifacts.Reduce(typeof(TReducer), EventSourceId.Unspecified, initial, events);
    }

    static ReadModelFold<TReadModel> CreateFold<TReadModel>(EventStoreForTesting store, Type readModelType)
        where TReadModel : class =>
        new()
        {
            ReadModelType = readModelType,
            EventStore = store,
            EventTypes = store.EventTypes,
            SchemaGenerator = store.JsonSchemaGenerator,
            ServiceProvider = store.ServiceProvider,
            ReducerType = FindReducerType(store, readModelType),
            ProjectionDefinition = ((Projections.Projections)store.Projections).Definitions.FirstOrDefault(definition =>
                definition.ReadModel == readModelType.GetReadModelIdentifier().Value)
        };

    static Type? FindReducerType(EventStoreForTesting store, Type readModelType)
    {
        if (store.ClientOptions.ExplicitArtifacts.Projections.Any(projection => projection.ReadModelType == readModelType)) return null;
        if (!store.Reducers.HasFor(readModelType)) return null;

        return store.Reducers.GetHandlerForReadModelType(readModelType).ReducerType;
    }

    static async Task<IReadOnlyDictionary<EventSourceId, TReadModel>> ReduceEventSources<TReadModel>(
        ReadModelFold<TReadModel> fold,
        IEnumerable<AppendedEvent> events,
        bool useOriginalContexts)
        where TReadModel : class
    {
        var instances = new Dictionary<EventSourceId, TReadModel>();
        foreach (var group in events.GroupBy(e => e.Context.EventSourceId))
        {
            var (primary, _) = await fold.Process(group.Select(ToInput), OriginalContexts(group, useOriginalContexts));
            if (primary is not null) instances[group.Key] = primary;
        }

        return instances;
    }

    static EventContext[]? OriginalContexts(IEnumerable<AppendedEvent> events, bool useOriginalContexts) =>
        useOriginalContexts ? events.Select(e => e.Context).ToArray() : null;

    static ReadModelEvent ToInput(AppendedEvent e) => new(e.Context.EventSourceId, e.Content, e.Context.EventSourceType, e.Context.EventStreamType, e.Context.EventStreamId, e.Context.Tags.Select(tag => tag.Value).ToArray());

    sealed class LocalArtifacts : IDisposable
    {
        readonly DefaultServiceProvider _services = new();

        internal LocalArtifacts()
        {
            var universe = TypeUniverse.Current;
            Activator = new ClientArtifactsActivator(_services, FrameworkNullLoggerFactory.Instance);
            Catalog = TestingArtifactCatalogs.GetOrCreate(universe, NamingPolicy, StoreName.Value, Provider);
            Schemas = new IsolatedJsonSchemaGenerator(SchemaGeneratorsForTesting.GetOrCreate(
                universe, NamingPolicy, Provider, () => TestingSchemaGenerator.Create(Provider, Activator, NamingPolicy, universe)));
            EventTypes = new EventTypes(StoreName, Schemas, Provider, new EventTypeMigrators(Provider, _services), NamingPolicy);
            EventTypes.UseMigrationServices(_services);
            Catalog.DiscoverEventTypes(EventTypes);
        }

        internal DefaultClientArtifactsProvider Provider => DefaultClientArtifactsProvider.Default;
        internal EventStoreName StoreName { get; } = new(EventStoreForTesting.DefaultEventStoreName);
        internal CamelCaseNamingPolicy NamingPolicy { get; } = new();
        internal IClientArtifactsActivator Activator { get; }
        internal TestingArtifactCatalog Catalog { get; }
        internal IsolatedJsonSchemaGenerator Schemas { get; }
        internal EventTypes EventTypes { get; }

        public void Dispose() => _services.Dispose();

        internal Task<TReadModel?> Reduce<TReadModel>(Type reducerType, EventSourceId eventSourceId, TReadModel? initial, object[] events)
            where TReadModel : class
        {
            var descriptor = new ReducerCatalog(Provider, EventTypes, new ReducerValidator()).Get(reducerType);
            if (descriptor.ReadModelType != typeof(TReadModel))
            {
                throw new ArgumentException($"Reducer '{reducerType}' does not reduce '{typeof(TReadModel)}'.", nameof(reducerType));
            }

            var invoker = ReducerInvokerSelector.Create(descriptor, EventTypes, Activator, NamingPolicy.GetReadModelName(descriptor.ReadModelType));
            var input = events.Select((@event, index) => new EventAndContext(
                @event,
                EventContext.For(eventSourceId, sequenceNumber: new((ulong)index)) with
                {
                    EventType = EventTypes.GetEventTypeFor(@event.GetType()),
                    Tags = @event.GetType().GetTags().Select(tag => new Tag(tag)).ToArray()
                }));
            return ReducerReadModelProcessor.Process(invoker, _services, input, initial);
        }
    }
}
