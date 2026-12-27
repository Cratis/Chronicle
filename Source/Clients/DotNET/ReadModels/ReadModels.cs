// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq.Expressions;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.ReadModelExplorer;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Transactions;
using Cratis.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModels"/>.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> to use.</param>
/// <param name="namingPolicy">The <see cref="INamingPolicy"/> to use for converting names during serialization.</param>
/// <param name="projections">Projections to get read models from.</param>
/// <param name="reducers">Reducers to get read models from.</param>
/// <param name="eventTypes">The <see cref="IEventTypes"/> for resolving event types.</param>
/// <param name="schemaGenerator">Schema generator to use.</param>
/// <param name="options">The <see cref="IOptions{ChronicleOptions}"/> for Chronicle configuration.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> to use for JSON serialization.</param>
/// <param name="readModelWatcherManager"><see cref="IReadModelWatcherManager"/> for managing watchers.</param>
/// <param name="reducerObservers"><see cref="IReducerObservers"/> for managing reducer observers.</param>
/// <param name="materializedReadModels">The <see cref="IMaterializedReadModels"/> for materialized read model operations.</param>
/// <param name="logger">The <see cref="ILogger{T}"/> for logging.</param>
public partial class ReadModels(
    IEventStore eventStore,
    INamingPolicy namingPolicy,
    IProjections projections,
    IReducers reducers,
    IEventTypes eventTypes,
    IJsonSchemaGenerator schemaGenerator,
    IOptions<ChronicleOptions> options,
    JsonSerializerOptions jsonSerializerOptions,
    IReadModelWatcherManager readModelWatcherManager,
    IReducerObservers reducerObservers,
    IMaterializedReadModels materializedReadModels,
    ILogger<ReadModels> logger) : IReadModels
{
    readonly IChronicleServicesAccessor _chronicleServicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;
    readonly SinkTypeId _defaultSinkTypeId = options.Value.DefaultSinkTypeId;
    readonly string _defaultSinkName = options.Value.DefaultSinkName ?? string.Empty;
    readonly ReadModelReleaser _releaser = new(
        eventStore,
        schemaGenerator,
        (eventStore.Connection as IChronicleServicesAccessor)!,
        jsonSerializerOptions,
        logger);

    /// <summary>
    /// Gets the <see cref="IMaterializedReadModels"/> for working with materialized read model instances.
    /// </summary>
    public IMaterializedReadModels Materialized => materializedReadModels;

    /// <inheritdoc/>
    public async Task Register()
    {
        var payload = PrepareRegistration();
        await RegisterPrepared(payload);
    }

    /// <inheritdoc/>
    public async Task Register<TReadModel>()
    {
        if (eventTypes.IsEventTarget(typeof(TReadModel)))
        {
            await RegisterEventTarget(typeof(TReadModel));
            return;
        }

        // A read model nothing in this client knows yet, carrying model-bound attributes, is a request to register it
        // explicitly - its projection is registered along with it, which in turn registers the read model below.
        if (NeedsModelBoundProjectionRegistration<TReadModel>())
        {
            await projections.Register<TReadModel>();
            return;
        }

        var (observerType, observerIdentifier) = GetObserverFor<TReadModel>();
        var readModelDefinitions = new List<ReadModelDefinition>()
        {
            new()
            {
                Type = new()
                {
                    Identifier = typeof(TReadModel).GetReadModelIdentifier(),
                    Generation = ReadModelGeneration.First,
                },
                ContainerName = GetContainerNameFor(typeof(TReadModel)),
                DisplayName = typeof(TReadModel).Name,
                Sink = new()
                {
                    ConfigurationId = Guid.Empty,
                    TypeId = GetSinkTypeIdFor(typeof(TReadModel)),
                    Name = GetSinkNameFor(typeof(TReadModel))
                },
                Schema = schemaGenerator.GenerateForReadModel(typeof(TReadModel)).ToJson(),
                Indexes = GetIndexesForType(typeof(TReadModel)),
                ObserverType = observerType,
                ObserverIdentifier = observerIdentifier,
                TimesOfDay = GetTimesOfDayFor(typeof(TReadModel))
            }
        };
        EnsureTimesOfDayAsTextIsSupported(readModelDefinitions);
        await _chronicleServicesAccessor.Services.ReadModels.RegisterMany(new RegisterManyRequest
        {
            EventStore = eventStore.Name,
            Owner = ReadModelOwner.Client,
            ReadModels = readModelDefinitions
        });
    }

    /// <inheritdoc/>
    public async Task<TReadModel> GetInstanceById<TReadModel>(ReadModelKey key, ReadModelSessionId? sessionId = null)
    {
        ReadProtectionGuard.Read(nameof(GetInstanceById));
        var readModelType = typeof(TReadModel);
        var result = await GetInstanceById(readModelType, key, sessionId);
        var instance = (TReadModel)result;

        // Only an in-process reduce leaves compliance- and security-protected values encrypted — the Kernel
        // releases whatever it serves from the materialized store.
        if (IsReducedInProcess(readModelType))
        {
            return await Release(instance);
        }

        return instance;
    }

    /// <inheritdoc/>
    public async Task<object> GetInstanceById(Type readModelType, ReadModelKey key, ReadModelSessionId? sessionId = null)
    {
        ReadProtectionGuard.Read(nameof(GetInstanceById));
        EventStreamReadModel.RequireStreamScope(readModelType);

        // Validate that the read model is known by either projections or reducers
        if (!projections.HasFor(readModelType) && !reducers.HasFor(readModelType))
        {
            throw new UnknownReadModel(readModelType);
        }

        if (IsReducedInProcess(readModelType))
        {
            // An unseeded (never-created) reducer-backed read model has no state yet. Return null — matching
            // the materialized path below that returns default! for a "null" document — rather than
            // throwing, so a nullable caller guard (state?.…) holds uniformly across both backings. A
            // throwing pre-check from a reactor on a passive reducer read model would otherwise freeze the
            // event-source partition permanently.
            var reducedInstance = await reducers.GetInstanceById(readModelType, key);
            return reducedInstance ?? default!;
        }

        var readModelIdentifier = readModelType.GetReadModelIdentifier();

        var request = new GetInstanceByKeyRequest
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            ReadModelIdentifier = readModelIdentifier,
            EventSequenceId = GetEventSequenceIdFor(readModelType),
            ReadModelKey = key,
            SessionId = sessionId?.Value.ToString() ?? string.Empty
        };

        var response = await _chronicleServicesAccessor.Services.ReadModels.GetInstanceByKey(request);
        return DeserializeInstance(readModelType, key, response);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TReadModel>> GetInstances<TReadModel>(EventCount? eventCount = null)
    {
        ReadProtectionGuard.Read(nameof(GetInstances));
        EventStreamReadModel.RequireStreamScope(typeof(TReadModel));
        var readModelType = typeof(TReadModel);

        // Validate that the read model is known by projections or reducers
        if (!projections.HasFor(readModelType) && !reducers.HasFor(readModelType))
        {
            throw new UnknownReadModel(readModelType);
        }

        // A bounded replay is a request to apply exactly that many events from the beginning, which the
        // materialized store cannot answer — reduce it in-process, as for a passive read model.
        if (ShouldReduceInProcess(readModelType, eventCount))
        {
            var reducerInstances = await reducers.GetInstances(readModelType, eventCount);
            return await Release(reducerInstances.Cast<TReadModel>());
        }

        var readModelIdentifier = readModelType.GetReadModelIdentifier();
        var eventCountValue = eventCount ?? EventCount.Unlimited;

        var request = new GetAllInstancesRequest
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            ReadModelIdentifier = readModelIdentifier,
            EventSequenceId = GetEventSequenceIdFor(readModelType),
            EventCount = eventCountValue.Value
        };

        var response = await _chronicleServicesAccessor.Services.ReadModels.GetAllInstances(request);
        var instances = response.Instances.Select(json => JsonSerializer.Deserialize<TReadModel>(json, jsonSerializerOptions)!);

        return await Release(instances);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ReadModelSnapshot<TReadModel>>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey)
    {
        ReadProtectionGuard.Read(nameof(GetSnapshotsById));
        EventStreamReadModel.RequireStreamScope(typeof(TReadModel));

        // Check for projection first
        if (projections.HasFor<TReadModel>())
        {
            var readModelType = typeof(TReadModel);
            var readModelIdentifier = readModelType.GetReadModelIdentifier();

            return await GetSnapshots<TReadModel>(readModelIdentifier, GetEventSequenceIdFor(readModelType), readModelKey);
        }

        // Explicitly check reducers existence using HasReducerFor(Type) to satisfy specs
        if (reducers.HasReducerFor(typeof(TReadModel)))
        {
            // Route via reducers internal retrieval to use correct event sequence
            var concreteReducers = reducers as Reducers.Reducers;
            if (concreteReducers is not null)
            {
                var reducerSnapshots = await concreteReducers.GetSnapshotsById<TReadModel>(readModelKey);
                return await ReleaseSnapshotInstances(reducerSnapshots);
            }

            // Fallback to generic retrieval if not the concrete type
            var readModelIdentifier = typeof(TReadModel).GetReadModelIdentifier();
            var handler = reducers.GetHandlerForReadModelType(typeof(TReadModel));

            return await ReleaseSnapshotInstances(
                await GetSnapshots<TReadModel>(readModelIdentifier, handler.EventSequenceId, readModelKey));
        }

        throw new UnknownReadModel(typeof(TReadModel));
    }

    /// <inheritdoc/>
    public async Task<ReadModelSnapshotPage<TReadModel>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey, ReadModelSnapshotRange range)
    {
        ReadProtectionGuard.Read(nameof(GetSnapshotsById));
        var readModelType = typeof(TReadModel);
        EventStreamReadModel.RequireStreamScope(readModelType);

        if (eventStore.Connection is not IKernelCapabilities { CapabilitiesAreKnown: true } capabilities ||
            !capabilities.Capabilities.Contains(KernelCapabilities.BoundedReadModelSnapshots))
        {
            throw new ReadModelSnapshotsCannotBeBounded(readModelType, "the connected kernel does not advertise bounded snapshots");
        }

        if (projections.HasFor<TReadModel>())
        {
            return await GetSnapshotPage<TReadModel>(GetEventSequenceIdFor(readModelType), readModelKey, range);
        }

        if (reducers.HasReducerFor(readModelType))
        {
            var handler = reducers.GetHandlerForReadModelType(readModelType);
            var page = await GetSnapshotPage<TReadModel>(handler.EventSequenceId, readModelKey, range);
            return page with { Snapshots = await ReleaseSnapshotInstances(page.Snapshots) };
        }

        throw new UnknownReadModel(readModelType);
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<TReadModel>> Observe<TReadModel>(Expression<Func<TReadModel, bool>>? filter = null)
    {
        ReadProtectionGuard.Read(nameof(Observe));
        EventStreamReadModel.RequireStreamScope(typeof(TReadModel));
        var readModelType = typeof(TReadModel);
        if (!projections.HasFor(readModelType) && !reducers.HasFor(readModelType))
        {
            throw new UnknownReadModel(readModelType);
        }

        if (IsPassive(readModelType))
        {
            throw new ReadModelCannotBeObserved(readModelType, "Passive read models have no materialized sink");
        }

        if (readModelType.IsEventTypeTarget())
        {
            throw new ReadModelCannotBeObserved(readModelType, "Event targets publish events instead of storing a collection");
        }

        var predicate = filter?.Compile();
        var instances = materializedReadModels.ObserveInstances<TReadModel>(InstanceCountToSkip.Zero, InstanceCount.Unlimited);
        return new ReadModelObservation<TReadModel>(instances.Select(set =>
            (IEnumerable<TReadModel>)(predicate is null ? set.ToArray() : set.Where(predicate).ToArray())));
    }

    /// <inheritdoc/>
    public IObservable<ReadModelChangeset<TReadModel>> Watch<TReadModel>()
    {
        ReadProtectionGuard.Read(nameof(Watch));
        EventStreamReadModel.RequireStreamScope(typeof(TReadModel));
        if (reducers.HasFor<TReadModel>())
        {
            var handler = reducers.GetHandlerForReadModelType(typeof(TReadModel));
            if (handler.IsObservedByKernel())
            {
                return GetReducerWatcher<TReadModel>().Observable;
            }

            return reducerObservers.GetWatcher<TReadModel>().Observable
                .Select(changeset => new ReadModelChangeset<TReadModel>(
                    changeset.Namespace,
                    changeset.ModelKey,
                    changeset.ReadModel,
                    changeset.Removed,
                    changeset.Removed ? ReadModelChangeType.Removed : ReadModelChangeType.Modified,
                    EventContext.EmptyWithEventSourceId(changeset.ModelKey)));
        }

        if (!projections.HasFor<TReadModel>())
        {
            throw new UnknownReadModel(typeof(TReadModel));
        }

        return readModelWatcherManager.GetWatcher<TReadModel>().Observable;
    }

    /// <inheritdoc/>
    public IReadModelWatcher<TReadModel> GetWatcherFor<TReadModel>()
    {
        ReadProtectionGuard.Read(nameof(GetWatcherFor));
        EventStreamReadModel.RequireStreamScope(typeof(TReadModel));
        if (reducers.HasFor<TReadModel>() && reducers.GetHandlerForReadModelType(typeof(TReadModel)).IsObservedByKernel())
        {
            return GetReducerWatcher<TReadModel>();
        }

        if (!projections.HasFor<TReadModel>())
        {
            throw new UnknownReadModel(typeof(TReadModel));
        }

        return readModelWatcherManager.GetWatcher<TReadModel>();
    }

    /// <inheritdoc/>
    public async Task DehydrateSession(ReadModelSessionId sessionId, Type readModelType, ReadModelKey readModelKey)
    {
        var readModelIdentifier = readModelType.GetReadModelIdentifier();

        var request = new DehydrateSessionRequest
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            ReadModelIdentifier = readModelIdentifier,
            EventSequenceId = GetEventSequenceIdFor(readModelType),
            ReadModelKey = readModelKey,
            SessionId = sessionId.Value.ToString()
        };

        await _chronicleServicesAccessor.Services.ReadModels.DehydrateSession(request);
    }

    /// <inheritdoc/>
    public Task<TReadModel> Release<TReadModel>(TReadModel instance) => _releaser.Release(instance);

    /// <inheritdoc/>
    public Task<IEnumerable<TReadModel>> Release<TReadModel>(IEnumerable<TReadModel> instances) => _releaser.Release(instances);

    static Exception SnapshotFailureFor(QueryResult<IEnumerable<ReadModelSnapshotResponse>> response, Type readModelType)
    {
        foreach (var message in response.ExceptionMessages)
        {
            var refusal = message switch
            {
                ReadModelSnapshotErrorCodes.RangeInvalid => ReadModelSnapshotRefusalReason.RangeInvalid,
                ReadModelSnapshotErrorCodes.LimitInvalid => ReadModelSnapshotRefusalReason.LimitInvalid,
                ReadModelSnapshotErrorCodes.ContinuationInvalid => ReadModelSnapshotRefusalReason.ContinuationInvalid,
                ReadModelSnapshotErrorCodes.ContinuationStale => ReadModelSnapshotRefusalReason.ContinuationStale,
                _ => (ReadModelSnapshotRefusalReason?)null
            };
            if (refusal is { } reason)
            {
                return new ReadModelSnapshotsRefused(reason, readModelType);
            }
        }

        return new QueryFailed(response.ValidationResults, response.ExceptionMessages, response.ExceptionStackTrace);
    }

    /// <summary>
    /// Gets the observer type and identifier for a read model handler.
    /// </summary>
    /// <param name="handler">The handler of the read model, if any.</param>
    /// <returns>The observer type and identifier.</returns>
    static (ReadModelObserverType Type, string Identifier) GetObserver(IHaveReadModel? handler) => handler switch
    {
        IReducerHandler reducer => (ReadModelObserverType.Reducer, reducer.Id.Value),
        IProjectionHandler projection => (ReadModelObserverType.Projection, projection.Id.Value),
        _ => (ReadModelObserverType.Projection, string.Empty)
    };

    object DeserializeInstance(Type readModelType, ReadModelKey key, GetInstanceByKeyResponse response)
    {
        var readModelJson = response.ReadModel;

        // A "null" JSON value means the model was not found in the sink (e.g. removed or never created).
        if (readModelJson == "null")
        {
            return default!;
        }

        // Mirror the __lastHandledEventSequenceNumber that the sink writes so that
        // GetInstanceById results are consistent with sink-stored read models.
        if (response.LastHandledEventSequenceNumber != EventSequenceNumber.Unavailable)
        {
            var jsonNode = JsonNode.Parse(readModelJson);
            if (jsonNode is JsonObject jsonObj)
            {
                jsonObj["__lastHandledEventSequenceNumber"] =
                    JsonValue.Create(response.LastHandledEventSequenceNumber);
                readModelJson = jsonObj.ToJsonString(jsonSerializerOptions);
            }
        }

        var instance = JsonSerializer.Deserialize(readModelJson, readModelType, jsonSerializerOptions);
        return instance ?? throw new InvalidOperationException($"Read model returned null for type '{readModelType.Name}' with key '{key.Value}'");
    }

    /// <summary>
    /// Reads the snapshots one read model instance passed through.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to read snapshots of.</typeparam>
    /// <param name="readModelIdentifier">The identifier of the read model.</param>
    /// <param name="eventSequenceId">The event sequence the read model observes.</param>
    /// <param name="readModelKey">The key of the instance.</param>
    /// <returns>The snapshots, oldest first.</returns>
    async Task<IEnumerable<ReadModelSnapshot<TReadModel>>> GetSnapshots<TReadModel>(
        ReadModelIdentifier readModelIdentifier,
        EventSequenceId eventSequenceId,
        ReadModelKey readModelKey)
    {
        var response = await _chronicleServicesAccessor.Services.ReadModelExplorer.AllSnapshotsForReadModel(
            new AllSnapshotsForReadModelRequest
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                ReadModel = readModelIdentifier,
                ReadModelKey = readModelKey,
                EventSequenceId = eventSequenceId
            });

        return response.Data.Select(snapshot => new ReadModelSnapshot<TReadModel>(
            JsonSerializer.Deserialize<TReadModel>(snapshot.Instance, jsonSerializerOptions)!,
            snapshot.Events.ToClient(eventStore.Name, eventStore.Namespace, eventTypes, jsonSerializerOptions),
            snapshot.Occurred,
            snapshot.CorrelationId)).ToList();
    }

    async Task<ReadModelSnapshotPage<TReadModel>> GetSnapshotPage<TReadModel>(
        EventSequenceId eventSequenceId,
        ReadModelKey readModelKey,
        ReadModelSnapshotRange range)
    {
        var response = await _chronicleServicesAccessor.Services.ReadModelExplorer.AllSnapshotsForReadModel(
            new AllSnapshotsForReadModelRequest
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                ReadModel = typeof(TReadModel).GetReadModelIdentifier(),
                ReadModelKey = readModelKey,
                EventSequenceId = eventSequenceId,
                From = range.From?.Value,
                To = range.To?.Value,
                Limit = range.Limit,
                ContinuationToken = range.ContinuationToken?.Value
            });

        if (!response.IsSuccess)
        {
            throw SnapshotFailureFor(response, typeof(TReadModel));
        }

        var data = response.Data.ToList();
        var token = data.LastOrDefault()?.ContinuationToken;
        var snapshots = data
            .Select(snapshot => new ReadModelSnapshot<TReadModel>(
                JsonSerializer.Deserialize<TReadModel>(snapshot.Instance, jsonSerializerOptions)!,
                snapshot.Events.ToClient(eventStore.Name, eventStore.Namespace, eventTypes, jsonSerializerOptions),
                snapshot.Occurred,
                snapshot.CorrelationId))
            .ToArray();
        return new(snapshots, string.IsNullOrEmpty(token) ? null : new(token));
    }

    /// <summary>
    /// Check whether a read model has to be reduced here rather than read from the Kernel's materialized store.
    /// </summary>
    /// <param name="readModelType">The read model type to check.</param>
    /// <returns>True when the read model is reducer-backed and passive, false otherwise.</returns>
    /// <remarks>
    /// A reducer-backed read model that is not passive is observed, so the Kernel already holds its state in a
    /// sink and serves it with compliance and security fields released. A passive one has no observer and
    /// therefore no sink to read from, so its state only exists once this client has folded the events for it.
    /// </remarks>
    bool IsReducedInProcess(Type readModelType) => reducers.HasFor(readModelType) && readModelType.IsPassive();

    /// <summary>
    /// Resolve the <see cref="EventSequenceId"/> a read model is built from.
    /// </summary>
    /// <param name="readModelType">The read model type to resolve for.</param>
    /// <returns>The <see cref="EventSequenceId"/> to ask the Kernel for the read model on.</returns>
    EventSequenceId GetEventSequenceIdFor(Type readModelType)
    {
        if (reducers.HasFor(readModelType))
        {
            return reducers.GetHandlerForReadModelType(readModelType).EventSequenceId;
        }

        return projections is IKnowProjectionEventSequences projectionSequences
            ? projectionSequences.GetEventSequenceIdForModel(readModelType)
            : EventSequenceId.Log;
    }

    async Task<IEnumerable<ReadModelSnapshot<TReadModel>>> ReleaseSnapshotInstances<TReadModel>(IEnumerable<ReadModelSnapshot<TReadModel>> snapshots)
    {
        var original = snapshots.ToArray();
        var released = await _releaser.Release(original.Select(snapshot => snapshot.Instance));
        return original.Zip(released, (snapshot, instance) => snapshot with { Instance = instance }).ToArray();
    }

    /// <summary>
    /// Creates the registration of an event type that is the target of a projection or reducer. No read model is
    /// registered for it: the registration names the event type, its schema and the sequence to publish to.
    /// </summary>
    /// <param name="eventTargetType">The event type.</param>
    /// <param name="observerType">Whether a projection or a reducer maintains it.</param>
    /// <param name="observerIdentifier">The identifier of that projection or reducer.</param>
    /// <returns>The <see cref="ReadModelDefinition"/> carrying the event sequence sink.</returns>
    /// <exception cref="TypeIsNotAnEventType">Thrown when the event type is not registered with this client.</exception>
    /// <exception cref="EventLogIsNotAPublicationTarget">Thrown when the destination is the event log.</exception>
    /// <exception cref="PrivateEventTypeCannotBePublishedToOutbox">Thrown when the outbox is the destination and the event type is not public.</exception>
    ReadModelDefinition CreateEventTargetDefinition(Type eventTargetType, ReadModelObserverType observerType, string observerIdentifier)
    {
        var descriptor = eventTypes.GetDescriptorFor(eventTargetType, eventStore.Name);
        if (descriptor.PublishingSequence == EventSequenceId.Log)
        {
            throw new EventLogIsNotAPublicationTarget(eventTargetType);
        }

        if (descriptor.PublishingSequence == EventSequenceId.Outbox && !descriptor.PublicationEligibility)
        {
            throw new PrivateEventTypeCannotBePublishedToOutbox(eventTargetType, eventStore.Name);
        }

        var eventType = descriptor.EventType;

        if (!eventTypes.HasFor(eventType.Id))
        {
            throw new TypeIsNotAnEventType(eventTargetType);
        }

        return new ReadModelDefinition
        {
            Type = new()
            {
                Identifier = eventTargetType.GetReadModelIdentifier(),
                Generation = ReadModelGeneration.First,
            },
            ContainerName = namingPolicy.GetReadModelName(eventTargetType),
            DisplayName = eventTargetType.Name,
            Sink = new()
            {
                ConfigurationId = Guid.Empty,
                TypeId = SinkTypeId.EventSequence,
                EventSequence = new()
                {
                    EventType = eventType.ToContract(),
                    EventSequence = descriptor.PublishingSequence.Value,
                    IsPublic = descriptor.PublicationEligibility
                }
            },
            Schema = schemaGenerator.GenerateEventTypeSchema(eventTargetType, eventTypes, eventStore.Connection.GetPreciseEventTypeSchemaSupport()).ToJson(),
            Indexes = [],
            ObserverType = observerType,
            ObserverIdentifier = observerIdentifier
        };
    }

    /// <summary>
    /// Resolves the container name for a read model type.
    /// </summary>
    /// <param name="readModelType">The read model type to resolve the container name for.</param>
    /// <returns>The container name override from a projection, or the naming policy's name.</returns>
    string GetContainerNameFor(Type readModelType) =>
        projections is IKnowReadModelContainerNames containerNames && containerNames.GetContainerNameOverride(readModelType) is { } containerName
            ? containerName
            : namingPolicy.GetReadModelName(readModelType);

    /// <summary>
    /// Resolves the <see cref="SinkTypeId"/> for a read model type.
    /// </summary>
    /// <param name="readModelType">The read model type to resolve the sink for.</param>
    /// <returns>The <see cref="SinkTypeId"/> to register the read model with.</returns>
    /// <remarks>
    /// Passive read models never have an observer writing to a materialized sink, so they register
    /// with <see cref="SinkTypeId.None"/>. This lets the kernel fall through to immediate
    /// projection when resolving the instance by key instead of reading an empty sink and returning null.
    /// </remarks>
    SinkTypeId GetSinkTypeIdFor(Type readModelType) =>
        IsPassive(readModelType) ? SinkTypeId.None : _defaultSinkTypeId;

    /// <summary>
    /// Resolves the name of the sink configuration a read model type stores to.
    /// </summary>
    /// <param name="readModelType">The read model type to resolve the sink name for.</param>
    /// <returns>The name from <see cref="SinkAttribute"/>, else <see cref="ChronicleOptions.DefaultSinkName"/>; empty for passive read models, which have no sink.</returns>
    string GetSinkNameFor(Type readModelType) =>
        IsPassive(readModelType) ? string.Empty : readModelType.GetSinkName() ?? _defaultSinkName;

    /// <summary>
    /// Resolves how a read model type stores its times of day.
    /// </summary>
    /// <param name="readModelType">The read model type to resolve the format for.</param>
    /// <returns>Text for a type with <see cref="TimesOfDayAsTextAttribute"/>, else date; always date for passive read models, which store nothing.</returns>
    TimeOfDayFormat GetTimesOfDayFor(Type readModelType) =>
        !IsPassive(readModelType) && readModelType.IsDefined(typeof(TimesOfDayAsTextAttribute), true) ? TimeOfDayFormat.Text : TimeOfDayFormat.Date;

    /// <summary>
    /// Refuses times of day as text when the kernel is known not to support it. Such a kernel ignores the choice and drops decimals silently.
    /// </summary>
    /// <param name="definitions">The definitions about to be registered.</param>
    /// <exception cref="TimesOfDayAsTextNotSupported">The kernel does not support times of day as text, or was never asked.</exception>
    /// <remarks>
    /// A skipped compatibility check never tells what the kernel supports, so the choice is refused. A check that is only unanswered
    /// so far refuses nothing, as a refusal lasts until the application starts again.
    /// </remarks>
    void EnsureTimesOfDayAsTextIsSupported(IEnumerable<ReadModelDefinition> definitions)
    {
        var asText = definitions.Where(_ => _.TimesOfDay == TimeOfDayFormat.Text).Select(_ => _.Type.Identifier).ToArray();
        if (asText.Length > 0 &&
            eventStore.Connection is IKernelCapabilities capabilities &&
            (capabilities.CapabilitiesAreKnown || eventStore.Connection is IKernelCompatibilityCheck { IsSkipped: true }) &&
            !capabilities.Capabilities.Contains(KernelCapabilities.TimesOfDayAsText))
        {
            throw new TimesOfDayAsTextNotSupported(asText);
        }
    }

    bool IsPassive(Type readModelType) =>
        readModelType.IsPassive() || (projections is IKnowPassiveProjections passiveProjections && passiveProjections.IsPassive(readModelType));

    List<IndexDefinition> GetIndexesForType(Type type) => new ReadModelIndexes(namingPolicy).For(type);

    async Task RegisterEventTarget(Type readModelType)
    {
        var handler = (IHaveReadModel?)projections.GetAllHandlers().FirstOrDefault(h => h.ReadModelType == readModelType)
            ?? reducers.GetAllHandlers().FirstOrDefault(h => h.ReadModelType == readModelType);
        var (observerType, observerIdentifier) = GetObserver(handler);
        await _chronicleServicesAccessor.Services.ReadModels.RegisterMany(new RegisterManyRequest
        {
            EventStore = eventStore.Name,
            Owner = ReadModelOwner.Client,
            ReadModels = [CreateEventTargetDefinition(readModelType, observerType, observerIdentifier)]
        });
    }

    bool NeedsModelBoundProjectionRegistration<TReadModel>() =>
        !projections.HasFor<TReadModel>() && !reducers.HasFor<TReadModel>() && typeof(TReadModel).HasModelBoundProjectionAttributes();

    (ReadModelObserverType Type, string Identifier) GetObserverFor<TReadModel>()
    {
        if (projections.HasFor<TReadModel>())
        {
            return GetObserver(projections.GetAllHandlers().FirstOrDefault(h => h.ReadModelType == typeof(TReadModel)));
        }

        return reducers.HasFor<TReadModel>()
            ? GetObserver(reducers.GetAllHandlers().FirstOrDefault(h => h.ReadModelType == typeof(TReadModel)))
            : (ReadModelObserverType.Projection, string.Empty);
    }

    IReadModelWatcher<TReadModel> GetReducerWatcher<TReadModel>()
    {
        // Start is idempotent; a cached watcher whose stream failed must be retried too.
        var watcher = readModelWatcherManager.GetWatcher<TReadModel>();
        watcher.Start();
        return watcher;
    }

    bool ShouldReduceInProcess(Type readModelType, EventCount? eventCount) =>
        reducers.HasFor(readModelType) && (readModelType.IsPassive() || eventCount is not null);
}
