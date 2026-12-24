// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Grpc.Core;
using ProtoBuf.Grpc;
using AppendedEvent = Cratis.Chronicle.Concepts.Events.AppendedEvent;

namespace Cratis.Chronicle.Services.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModels"/>.
/// </summary>
/// <param name="grainFactory">The grain factory.</param>
/// <param name="storage">The storage.</param>
/// <param name="readBindings">The bindings for resolving materialized read destinations.</param>
/// <param name="expandoObjectConverter">The expando object converter.</param>
/// <param name="reducerMediator">The reducer mediator.</param>
/// <param name="changesetMediator">The <see cref="IProjectionChangesetMediator"/> for forwarding watched changesets to client streams.</param>
/// <param name="localSiloDetails">The <see cref="ILocalSiloDetails"/> for pinning the watch subscriber grain to this silo.</param>
/// <param name="complianceHelper">The <see cref="IReadModelsCompliance"/> for decrypting compliance and security fields.</param>
/// <param name="materializedReadModels">The <see cref="IMaterializedReadModelStore"/> for reading instances that are already materialized.</param>
/// <param name="jsonSerializerOptions">The JSON serializer options.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="eventCompliance">The <see cref="IEventCompliance"/> for releasing events handed to a client reducer.</param>
/// <param name="eventGenerationRelease">The release boundary for reducers with pinned generations.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
internal sealed class ReadModels(
    IGrainFactory grainFactory,
    IStorage storage,
    IReadModelReadBindings readBindings,
    IExpandoObjectConverter expandoObjectConverter,
    IReducerMediator reducerMediator,
    IProjectionChangesetMediator changesetMediator,
    ILocalSiloDetails localSiloDetails,
    IReadModelsCompliance complianceHelper,
    IMaterializedReadModelStore materializedReadModels,
    JsonSerializerOptions jsonSerializerOptions,
    INamespaceCasing namespaceCasing,
    IReadModelSinkProvenance provenance,
    IEventCompliance eventCompliance,
    IEventGenerationRelease eventGenerationRelease,
    IRegistrationTelemetry? telemetry = null) : IReadModels
{
    /// <summary>
    /// Gets or sets the delay between attempts to resolve a read model definition.
    /// </summary>
    internal TimeSpan ReadModelDefinitionRetryDelay { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Gets or sets the interval at which a live watch re-registers itself with its changeset notifier.
    /// </summary>
    internal TimeSpan WatchRegistrationRefreshInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <inheritdoc/>
    public async Task RegisterMany(RegisterManyRequest request, CallContext context = default)
    {
        using var duration = RegistrationTelemetry.StartDuration(telemetry, RegistrationKind.ReadModels);
        telemetry?.Received(RegistrationKind.ReadModels, request.ReadModels.Count);
        try
        {
            await SystemStoreGuard.EnsureNotSystem(context, new(request.EventStore), StoreAccess.Manage);
            foreach (var definition in request.ReadModels)
            {
                SystemStoreGuard.EnsureNotSystem(new(request.EventStore, definition.Type.Identifier, definition.ObserverIdentifier));
            }
        }
        catch
        {
            telemetry?.Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Refused);
            throw;
        }

        var readModelsManager = grainFactory.GetReadModelsManager(request.EventStore);
        var readModelDefinitions = request.ReadModels.Select(definition => definition.ToChronicle(request.Owner, request.Source)).ToArray();
        var unchanged = false;
        try
        {
            unchanged = await readModelsManager.IsUnchanged(readModelDefinitions);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The check is optional, including when an older silo does not support it.
        }

        if (unchanged)
        {
            telemetry?.Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Unchanged);
            return;
        }

        try
        {
            using var route = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.ReadModels);
            await readModelsManager.Register(readModelDefinitions);
        }
        catch (ReadModelContainerChangeRequiresExplicitUpdate exception)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, exception.Message));
        }
        catch (ReadModelContainerReservedForReplay exception)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, exception.Message));
        }
    }

    /// <inheritdoc/>
    public async Task RegisterSingle(RegisterSingleRequest request, CallContext context = default)
    {
        using var duration = RegistrationTelemetry.StartDuration(telemetry, RegistrationKind.ReadModels);
        telemetry?.Received(RegistrationKind.ReadModels, 1);
        try
        {
            await SystemStoreGuard.EnsureNotSystem(context, new(request.EventStore), StoreAccess.Manage);
            SystemStoreGuard.EnsureNotSystem(new(request.EventStore, request.ReadModel.Type.Identifier, request.ReadModel.ObserverIdentifier));
        }
        catch
        {
            telemetry?.Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Refused);
            throw;
        }

        var readModelsManager = grainFactory.GetReadModelsManager(request.EventStore);
        var readModelDefinition = request.ReadModel.ToChronicle(request.Owner, request.Source);
        var unchanged = false;
        try
        {
            unchanged = await readModelsManager.IsUnchanged([readModelDefinition]);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The check is optional, including when an older silo does not support it.
        }

        if (unchanged)
        {
            telemetry?.Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Unchanged);
            return;
        }

        try
        {
            using var route = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.ReadModels);
            await readModelsManager.RegisterSingle(readModelDefinition);
        }
        catch (ReadModelContainerChangeRequiresExplicitUpdate exception)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, exception.Message));
        }
        catch (ReadModelContainerReservedForReplay exception)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, exception.Message));
        }
    }

    /// <inheritdoc/>
    public async Task UpdateDefinition(UpdateDefinitionRequest request, CallContext context = default)
    {
        await SystemStoreGuard.EnsureNotSystem(context, new(request.EventStore), StoreAccess.Manage);
        SystemStoreGuard.EnsureNotSystem(new(request.EventStore, request.ReadModel.Type.Identifier, request.ReadModel.ObserverIdentifier));
        var readModelsManager = grainFactory.GetReadModelsManager(request.EventStore);
        var existingDefinitions = await readModelsManager.GetDefinitions();
        var existingDefinition = existingDefinitions.FirstOrDefault(d => d.Identifier == request.ReadModel.Type.Identifier) ??
            throw new InvalidOperationException($"Read model with identifier '{request.ReadModel.Type.Identifier}' not found.");

        var schema = await JsonSchema.FromJsonAsync(request.ReadModel.Schema);
        var indexes = ReadModelIndexUpdates.Apply(request.ReadModel.Indexes, existingDefinition.Indexes, request.ReplaceIndexes);

        var updatedDefinition = new Concepts.ReadModels.ReadModelDefinition(
            existingDefinition.Identifier,
            request.ReadModel.ContainerName,
            existingDefinition.DisplayName,
            existingDefinition.Owner,
            existingDefinition.Source,
            existingDefinition.ObserverType,
            existingDefinition.ObserverIdentifier,
            existingDefinition.Sink,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { (ReadModelGeneration)request.ReadModel.Type.Generation, schema }
            },
            indexes);

        await readModelsManager.UpdateDefinition(updatedDefinition);
    }

    /// <inheritdoc/>
    public async Task<GetDefinitionsResponse> GetDefinitions(GetDefinitionsRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore), StoreAccess.Read);
        var readModelsManager = grainFactory.GetReadModelsManager(request.EventStore);
        var definitions = await readModelsManager.GetDefinitions();
        return new()
        {
            ReadModels = definitions.Select(_ => _.ToContract()).ToList()
        };
    }

    /// <inheritdoc/>
    public async Task<GetOccurrencesResponse> GetOccurrences(GetOccurrencesRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace), StoreAccess.Read);
        var readModelReplayManager = grainFactory.GetReadModelReplayManager(request.EventStore, request.Namespace, request.Type.Identifier);
        var occurrences = await readModelReplayManager.GetOccurrences();
        return new()
        {
            Occurrences = occurrences.Select(_ => _.ToContract()).ToList()
        };
    }

    /// <inheritdoc/>
    public async Task<GetInstancesResponse> GetInstances(GetInstancesRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModel, request.Occurrence), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var readModel = grainFactory.GetReadModel(request.ReadModel, request.EventStore);
        var definition = await readModel.GetKnownDefinition(request.ReadModel);
        var occurrence = string.IsNullOrEmpty(request.Occurrence) ? null : (ReadModelContainerName)request.Occurrence;
        var binding = await readBindings.ResolveOrReject(grainFactory, request.EventStore, request.Namespace, definition, occurrence);
        var skip = Math.Max(0, request.Page * request.PageSize);

        var (instances, totalCount) = await RetryLater.ReadPrimary(() => binding.GetInstances(skip, request.PageSize));

        var schema = definition.GetSchemaForLatestGeneration();
        var releasedInstances = await complianceHelper.Release(
            request.EventStore,
            request.Namespace,
            schema,
            instances);

        var instancesAsJson = releasedInstances.Select(instance => JsonSerializer.Serialize(instance.WithoutInitializationState(schema))).ToList();
        binding.Lease.Check();
        return new()
        {
            Instances = instancesAsJson,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    /// <inheritdoc/>
    public async Task<GetInstanceByKeyResponse> GetInstanceByKey(GetInstanceByKeyRequest request, CallContext context = default)
    {
        if (EventSequenceIdExtensions.IsSystemSequence(request.EventSequenceId)) throw SystemStoreGuard.RefusedException();
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModelIdentifier, request.EventSequenceId, request.SessionId), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var readModel = grainFactory.GetReadModel(request.ReadModelIdentifier, request.EventStore);
        var definition = await GetSupportedDefinition(request.EventStore, request.Namespace, readModel, request.ReadModelIdentifier);

        var streamScoped = !string.IsNullOrEmpty(request.EventStreamType) || !string.IsNullOrEmpty(request.EventStreamId);
        if (streamScoped && (string.IsNullOrEmpty(request.EventStreamType) || ((EventStreamType)request.EventStreamType).IsAll))
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Stream-scoped decision reads require an explicit event stream type."));
        }
        if (streamScoped && definition.ObserverType != Concepts.ReadModels.ReadModelObserverType.Projection)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Stream-scoped decision reads require a projection."));
        }
        var streamScope = streamScoped
            ? new ImmediateProjectionStreamScope(
                string.IsNullOrEmpty(request.EventSourceId) ? request.ReadModelKey : request.EventSourceId,
                string.IsNullOrEmpty(request.EventSourceType) ? null : (EventSourceType)request.EventSourceType,
                string.IsNullOrEmpty(request.EventStreamType) ? EventStreamType.All : (EventStreamType)request.EventStreamType,
                string.IsNullOrEmpty(request.EventStreamId) ? EventStreamId.Default : (EventStreamId)request.EventStreamId)
            : null;

        // A materialized read model — projection or reducer alike — already has its state written to the sink by
        // its observer, so read it from there rather than re-projecting or round-tripping to a connected reducer
        // client. For a projection this is also the only path that reflects joins and custom key resolvers
        // (UsingKey), because ImmediateProjection replays by EventSourceId alone and misses cross-source events.
        // Session reads fold from storage on every call, and an unspecified key ("*") cannot be looked up by
        // key at all, so both of those keep replaying.
        if (!streamScoped && materializedReadModels.IsMaterialized(definition) &&
            string.IsNullOrEmpty(request.SessionId) &&
            request.ReadModelKey != ReadModelKey.Unspecified.Value)
        {
            return await GetMaterializedInstanceByKey(request, definition);
        }

        if (definition.ObserverType == Concepts.ReadModels.ReadModelObserverType.Projection)
        {
            var projectionKey = !string.IsNullOrEmpty(request.SessionId)
                ? new ImmediateProjectionKey(
                    (ProjectionId)definition.ObserverIdentifier.Value,
                    request.EventStore,
                    request.Namespace,
                    request.EventSequenceId,
                    request.ReadModelKey,
                    (ProjectionSessionId)Guid.Parse(request.SessionId),
                    streamScope)
                : new ImmediateProjectionKey(
                    (ProjectionId)definition.ObserverIdentifier.Value,
                    request.EventStore,
                    request.Namespace,
                    request.EventSequenceId,
                    request.ReadModelKey,
                    StreamScope: streamScope);

            var projection = grainFactory.GetGrain<IImmediateProjection>(projectionKey);
            var result = await projection.GetModelInstance();

            if (!result.HasReadModel)
            {
                return new GetInstanceByKeyResponse
                {
                    ReadModel = "null",
                    ProjectedEventsCount = (ulong)result.ProjectedEventsCount,
                    LastHandledEventSequenceNumber = result.LastHandledEventSequenceNumber,
                    StreamScoped = streamScoped
                };
            }

            var immediateSchema = definition.GetSchemaForLatestGeneration();
            var releasedReadModel = await ReleaseProjectedReadModel(
                result.ReadModel,
                immediateSchema,
                request.EventStore,
                request.Namespace,
                request.ReadModelKey);

            return new GetInstanceByKeyResponse
            {
                ReadModel = releasedReadModel.ToJsonString(jsonSerializerOptions),
                ProjectedEventsCount = (ulong)result.ProjectedEventsCount,
                LastHandledEventSequenceNumber = result.LastHandledEventSequenceNumber,
                StreamScoped = streamScoped
            };
        }

        var reducerContext = await GetConnectedReducerContext(definition, request.EventStore, request.Namespace, request.EventSequenceId);
        var reducerEvents = await GetEventsForReducer(
            request.EventStore,
            request.Namespace,
            request.EventSequenceId,
            reducerContext.Subscription,
            eventSourceId: request.ReadModelKey,
            eventTypes: reducerContext.EventTypes);

        var reduceResult = await ReduceWithConnectedClient(
            reducerContext.ReducerId,
            reducerContext.ConnectionId,
            request.EventStore,
            request.Namespace,
            request.ReadModelKey,
            reducerEvents,
            initialState: null);

        if (reduceResult.ReadModelState is null)
        {
            return new GetInstanceByKeyResponse
            {
                ReadModel = "{}",
                ProjectedEventsCount = (ulong)reducerEvents.Count,
                LastHandledEventSequenceNumber = reduceResult.ObserverResult.LastSuccessfulObservation
            };
        }

        var readModelSchema = (await storage.GetEventStore(request.EventStore).ReadModels.Get(definition.Identifier)).GetSchemaForLatestGeneration();
        var withheld = await complianceHelper.WithholdErased(
            request.EventStore,
            request.Namespace,
            readModelSchema,
            reducerEvents.Count > 0 ? reducerEvents[0].Context.ResolveComplianceIdentifier(request.ReadModelKey) : request.ReadModelKey,
            reduceResult.ReadModelState);

        return new GetInstanceByKeyResponse
        {
            ReadModel = expandoObjectConverter.ToJsonObject(withheld, readModelSchema).ToJsonString(jsonSerializerOptions),
            ProjectedEventsCount = (ulong)reducerEvents.Count,
            LastHandledEventSequenceNumber = reduceResult.ObserverResult.LastSuccessfulObservation
        };
    }

    /// <inheritdoc/>
    public async Task<GetAllInstancesResponse> GetAllInstances(GetAllInstancesRequest request, CallContext context = default)
    {
        if (EventSequenceIdExtensions.IsSystemSequence(request.EventSequenceId)) throw SystemStoreGuard.RefusedException();
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModelIdentifier, request.EventSequenceId), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var readModel = grainFactory.GetReadModel(request.ReadModelIdentifier, request.EventStore);
        var definition = await GetSupportedDefinition(request.EventStore, request.Namespace, readModel, request.ReadModelIdentifier);

        // Every instance of a materialized read model is already in the sink, so read them from there. An
        // explicit event count is a request to re-apply exactly that many events from the beginning, which
        // only the replay path below can answer.
        if (materializedReadModels.IsMaterialized(definition) && request.EventCount == ulong.MaxValue)
        {
            return await GetAllMaterializedInstances(request, definition);
        }

        if (definition.ObserverType != Concepts.ReadModels.ReadModelObserverType.Projection)
        {
            var reducerContext = await GetConnectedReducerContext(definition, request.EventStore, request.Namespace, request.EventSequenceId);
            var reducerEvents = await GetEventsForReducer(
                request.EventStore,
                request.Namespace,
                request.EventSequenceId,
                reducerContext.Subscription,
                eventTypes: reducerContext.EventTypes,
                eventCount: request.EventCount);

            var reducerReadModelDefinition = await storage.GetEventStore(request.EventStore).ReadModels.Get(definition.Identifier);
            var readModelSchema = reducerReadModelDefinition.GetSchemaForLatestGeneration();
            var reducedReadModels = new List<string>();

            var orderedReducerEvents = reducerEvents.OrderBy(@event => @event.Context.SequenceNumber).ToList();
            foreach (var eventsForPartition in orderedReducerEvents
                         .GroupBy(@event => @event.Context.EventSourceId)
                         .Select(group => group.ToList()))
            {
                var eventSourceId = eventsForPartition[0].Context.EventSourceId;
                var reduceResult = await ReduceWithConnectedClient(
                    reducerContext.ReducerId,
                    reducerContext.ConnectionId,
                    request.EventStore,
                    request.Namespace,
                    eventSourceId,
                    eventsForPartition,
                    initialState: null);

                if (reduceResult.ReadModelState is null)
                {
                    continue;
                }

                var identifier = eventsForPartition[0].Context.ResolveComplianceIdentifier(eventSourceId);
                var dictionary = (IDictionary<string, object?>)reduceResult.ReadModelState;
                if (!dictionary.TryGetValue(WellKnownProperties.Subject, out var storedSubject) || string.IsNullOrWhiteSpace(storedSubject?.ToString()))
                {
                    dictionary[WellKnownProperties.Subject] = identifier;
                }

                var withheld = await complianceHelper.WithholdErased(
                    request.EventStore,
                    request.Namespace,
                    readModelSchema,
                    identifier,
                    reduceResult.ReadModelState);

                reducedReadModels.Add(expandoObjectConverter.ToJsonObject(withheld, readModelSchema).ToJsonString(jsonSerializerOptions));
            }

            return new GetAllInstancesResponse
            {
                Instances = reducedReadModels,
                ProcessedEventsCount = (ulong)reducerEvents.Count
            };
        }

        var eventSequenceStorage = storage
            .GetEventStore(request.EventStore)
            .GetNamespace(request.Namespace)
            .GetEventSequence(request.EventSequenceId);

        var readModelDefinition = await storage.GetEventStore(request.EventStore).ReadModels.Get(definition.Identifier);
        var projectionKey = new ProjectionKey((ProjectionId)definition.ObserverIdentifier.Value, request.EventStore);
        var projection = grainFactory.GetGrain<IProjection>(projectionKey);
        var projectionDefinition = await projection.GetDefinition();
        var eventTypes = projectionDefinition.SubscribesToAllEvents ? [] : await projection.GetEventTypes();

        // Get events from the beginning, optionally limited by event count
        var events = new List<AppendedEvent>();

        if (request.EventCount == ulong.MaxValue)
        {
            // Get all events
            using var cursor = await eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: null, eventTypes: eventTypes);
            while (await cursor.MoveNext())
            {
                if (!cursor.Current.Any())
                {
                    break;
                }
                events.AddRange(cursor.Current);
            }
        }
        else
        {
            // Get limited number of events
            using var cursor = await eventSequenceStorage.GetEventsWithLimit(EventSequenceNumber.First, (int)request.EventCount, eventTypes: eventTypes);
            while (await cursor.MoveNext())
            {
                events.AddRange(cursor.Current);
            }
        }

        // Process events to get all instances grouped by event source ID
        var result = await projection.Process(request.Namespace, events);
        var schema = readModelDefinition.GetSchemaForLatestGeneration();
        var readModels = new List<string>();
        foreach (var instance in result)
        {
            var dictionary = (IDictionary<string, object?>)instance;
            var subject = GetOrInferSubject(dictionary);
            if (!string.IsNullOrWhiteSpace(subject))
            {
                dictionary[WellKnownProperties.Subject] = subject;
            }

            var decrypted = await complianceHelper.Release(
                request.EventStore,
                request.Namespace,
                schema,
                instance);

            readModels.Add(SerializeInstance(decrypted, schema));
        }

        return new GetAllInstancesResponse
        {
            Instances = readModels,
            ProcessedEventsCount = (ulong)events.Count
        };
    }

    /// <inheritdoc/>
    public IObservable<ReadModelChangeset> Watch(WatchRequest request, CallContext context = default) =>
        EventSequenceIdExtensions.IsSystemSequence(request.EventSequenceId)
            ? Observable.Throw<ReadModelChangeset>(SystemStoreGuard.RefusedException())
            : SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModelIdentifier, request.EventSequenceId), StoreAccess.Read, () => WatchGuarded(request))
                .TakeUntil(context.CancellationToken);

    /// <inheritdoc/>
    public async Task DehydrateSession(DehydrateSessionRequest request, CallContext context = default)
    {
        if (EventSequenceIdExtensions.IsSystemSequence(request.EventSequenceId)) throw SystemStoreGuard.RefusedException();
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ReadModelIdentifier, request.EventSequenceId, request.SessionId), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var readModel = grainFactory.GetReadModel(request.ReadModelIdentifier, request.EventStore);
        var definition = await GetSupportedDefinition(request.EventStore, request.Namespace, readModel, request.ReadModelIdentifier);

        if (definition.ObserverType == Concepts.ReadModels.ReadModelObserverType.Projection)
        {
            var streamScope = !string.IsNullOrEmpty(request.EventStreamType) || !string.IsNullOrEmpty(request.EventStreamId)
                ? new ImmediateProjectionStreamScope(
                    string.IsNullOrEmpty(request.EventSourceId) ? request.ReadModelKey : request.EventSourceId,
                    string.IsNullOrEmpty(request.EventSourceType) ? null : (EventSourceType)request.EventSourceType,
                    string.IsNullOrEmpty(request.EventStreamType) ? EventStreamType.All : (EventStreamType)request.EventStreamType,
                    string.IsNullOrEmpty(request.EventStreamId) ? EventStreamId.Default : (EventStreamId)request.EventStreamId)
                : null;
            var projectionKey = new ImmediateProjectionKey(
                (ProjectionId)definition.ObserverIdentifier.Value,
                request.EventStore,
                request.Namespace,
                request.EventSequenceId,
                request.ReadModelKey,
                (ProjectionSessionId)Guid.Parse(request.SessionId),
                streamScope);

            var projection = grainFactory.GetGrain<IImmediateProjection>(projectionKey);
            await projection.Dehydrate();
        }
        else
        {
            throw new NotSupportedException("Server-side reducer session dehydration is not yet supported. Reducers typically run client-side.");
        }
    }

    IObservable<ReadModelChangeset> WatchGuarded(WatchRequest request)
    {
        var readModel = grainFactory.GetReadModel(request.ReadModelIdentifier, request.EventStore);

        return Observable.Create<ReadModelChangeset>(async (observer, cancellationToken) =>
        {
            request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
            var definition = await WaitForReadModelDefinition(readModel, request.ReadModelIdentifier, cancellationToken);
            await ReadModelPublicReadGuard.Ensure(provenance, grainFactory, request.EventStore, request.Namespace, definition);

            var schema = definition.GetSchemaForLatestGeneration();
            var subscriptionId = Guid.NewGuid();

            // Register the forwarder that decrypts a changeset and pushes it onto this client's gRPC
            // stream into this silo's changeset mediator. The per-watch subscriber grain below is
            // pinned to this silo, so the notifier -> subscriber -> mediator -> stream path ends with
            // a strictly in-process hop. This mirrors the reducer/reactor delivery pattern and
            // replaces the previous CreateObjectReference grain-observer callback, whose one-way
            // dispatch from the notifier grain was silently dropped on slower backends.
            changesetMediator.Subscribe(subscriptionId, async (namespaceName, readModelKey, readModelInstance, change) =>
            {
                // Defence in depth: the notifier is scoped to this watch's event store and namespace, but a changeset
                // of any other namespace is dropped before it is released with that namespace's keys.
                if (namespaceName != (EventStoreNamespaceName)request.Namespace)
                {
                    return;
                }

                // Decrypt through the shared release path so observable queries resolve the compliance
                // subject exactly like one-shot queries (explicit __subject, else inferred from _id/id).
                var decrypted = await ReleaseJsonForReadModel(request.EventStore, namespaceName, schema, readModelInstance, change: change);
                observer.OnNext(new ReadModelChangeset
                {
                    Namespace = namespaceName,
                    ModelKey = readModelKey,
                    ReadModel = decrypted.ToJsonString(jsonSerializerOptions),
                    Removed = change.ChangeType == Concepts.ReadModels.ReadModelChangeType.Removed,
                    ChangeType = change.ChangeType switch
                    {
                        Concepts.ReadModels.ReadModelChangeType.Added => Contracts.ReadModels.ReadModelChangeType.Added,
                        Concepts.ReadModels.ReadModelChangeType.Removed => Contracts.ReadModels.ReadModelChangeType.Removed,
                        _ => Contracts.ReadModels.ReadModelChangeType.Modified
                    },
                    EventSequenceNumber = change.EventSequenceNumber.Value,
                    Occurred = change.Occurred,
                    CorrelationId = change.CorrelationId.Value
                });
            });

            // The subscriber grain carries this silo's address in its key so [ConnectedObserverPlacement]
            // pins it here; the subscription id travels in the event source id slot. The notifier reaches
            // it as an ordinary — reliably routed — grain reference rather than an object reference.
            var subscriberKey = new ObserverSubscriberKey(
                new ObserverId(definition.ObserverIdentifier.Value),
                request.EventStore,
                request.Namespace,
                request.EventSequenceId,
                subscriptionId.ToString("N"),
                localSiloDetails.SiloAddress.ToParsableString());
            var subscriber = grainFactory.GetGrain<IReadModelChangesetSubscriber>(subscriberKey);
            var notifier = grainFactory.GetGrain<IProjectionChangesetNotifier>(new ProjectionChangesetNotifierKey(definition.ObserverIdentifier.Value, request.EventStore, request.Namespace));
            try
            {
                await notifier.Subscribe(subscriber);

                // Notify the client that the watch subscription is now active. Any changeset produced
                // from this point on reaches the forwarder registered above.
                observer.OnNext(new ReadModelChangeset { Subscribed = true });

                await RefreshWatchRegistration(notifier, subscriber, cancellationToken);
            }
            finally
            {
                try
                {
                    await notifier.Unsubscribe(subscriber).ConfigureAwait(false);
                }
                finally
                {
                    changesetMediator.Unsubscribe(subscriptionId);
                }
            }
        });
    }

    async Task RefreshWatchRegistration(IProjectionChangesetNotifier notifier, IReadModelChangesetSubscriber subscriber, CancellationToken cancellationToken)
    {
        // The notifier keeps its registrations in memory, so a lost activation forgets this watch. Registering again is
        // idempotent and reactivates the notifier. A transient failure must not end the stream: the client only watches
        // again on reconnect, so the next tick simply tries again.
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(WatchRegistrationRefreshInterval, TimeProvider.System, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await notifier.Subscribe(subscriber);
            }
            catch (Exception)
            {
                // Stop a canceled watch; otherwise the next tick retries the registration.
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    async Task<Concepts.ReadModels.ReadModelDefinition> GetSupportedDefinition(EventStoreName eventStore, EventStoreNamespaceName @namespace, IReadModel readModel, ReadModelIdentifier identifier)
    {
        var definition = await readModel.GetKnownDefinition(identifier);
        await ReadModelPublicReadGuard.Ensure(provenance, grainFactory, eventStore, @namespace, definition);
        return definition;
    }

    async Task<GetInstanceByKeyResponse> GetMaterializedInstanceByKey(GetInstanceByKeyRequest request, Concepts.ReadModels.ReadModelDefinition definition)
    {
        var key = new Key(request.ReadModelKey, ArrayIndexers.NoIndexers);
        var instance = await RetryLater.ReadPrimary(() => materializedReadModels.FindByKey(request.EventStore, request.Namespace, definition, key));

        // Nothing in the sink means the instance was either never created or removed. The observer is
        // authoritative for a materialized read model, so answer with a null model rather than falling back to
        // a replay that would resurrect it.
        if (instance is null)
        {
            return new GetInstanceByKeyResponse
            {
                ReadModel = "null",
                ProjectedEventsCount = 0,
                LastHandledEventSequenceNumber = EventSequenceNumber.Unavailable
            };
        }

        var schema = definition.GetSchemaForLatestGeneration();
        var jsonObject = expandoObjectConverter.ToJsonObject(instance.WithoutInitializationState(schema), schema);

        return new GetInstanceByKeyResponse
        {
            ReadModel = jsonObject.ToJsonString(jsonSerializerOptions),
            ProjectedEventsCount = 0,
            LastHandledEventSequenceNumber = instance.GetLastHandledEventSequenceNumber()
        };
    }

    async Task<GetAllInstancesResponse> GetAllMaterializedInstances(GetAllInstancesRequest request, Concepts.ReadModels.ReadModelDefinition definition)
    {
        var instances = await RetryLater.ReadPrimary(() => materializedReadModels.GetAllInstances(request.EventStore, request.Namespace, definition));
        var schema = definition.GetSchemaForLatestGeneration();

        return new GetAllInstancesResponse
        {
            Instances = instances.Select(instance => SerializeInstance(instance, schema)).ToList(),
            ProcessedEventsCount = 0
        };
    }

    string SerializeInstance(ExpandoObject instance, JsonSchema schema)
    {
        var jsonObject = expandoObjectConverter.ToJsonObject(instance.WithoutInitializationState(schema), schema);

        // ToJsonObject drops the last handled event sequence number when the schema does not describe it, so
        // put it back — clients mirror it onto the instance to tell how far it has been brought up to date.
        var lastHandled = instance.GetLastHandledEventSequenceNumber();
        if (lastHandled != EventSequenceNumber.Unavailable)
        {
            jsonObject[WellKnownProperties.LastHandledEventSequenceNumber] = JsonValue.Create(lastHandled.Value);
        }

        return jsonObject.ToJsonString(jsonSerializerOptions);
    }

    async Task<Concepts.ReadModels.ReadModelDefinition> WaitForReadModelDefinition(IReadModel readModel, ReadModelIdentifier readModelIdentifier, CancellationToken cancellationToken)
    {
        const int maxRetries = 50;

        for (var i = 0; i < maxRetries; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var definition = await readModel.GetDefinition();
            if (definition?.Sink is not null && !string.IsNullOrEmpty(definition.ObserverIdentifier?.Value))
            {
                return definition;
            }

            await Task.Delay(ReadModelDefinitionRetryDelay, TimeProvider.System, cancellationToken);
        }

        throw new ReadModelNotFound(readModelIdentifier);
    }

    async Task<ConnectedReducerContext> GetConnectedReducerContext(
        Concepts.ReadModels.ReadModelDefinition definition,
        string eventStoreName,
        string namespaceName,
        string eventSequenceId)
    {
        var reducerId = (ReducerId)definition.ObserverIdentifier.Value;
        var observer = grainFactory.GetGrain<IObserver>(new ObserverKey(reducerId, eventStoreName, namespaceName, eventSequenceId));
        var subscription = await observer.GetSubscription();
        if (!subscription.IsSubscribed || subscription.Arguments is not ConnectedClient connectedClient)
        {
            throw new NotSupportedException($"Reducer '{reducerId}' is not connected. Reducer read model retrieval requires an active connected client.");
        }

        var eventTypes = await observer.GetEventTypes();
        return new ConnectedReducerContext(reducerId, connectedClient.ConnectionId, eventTypes, subscription);
    }

    async Task<List<AppendedEvent>> GetEventsForReducer(
        string eventStoreName,
        string namespaceName,
        string eventSequenceId,
        ObserverSubscription subscription,
        EventSourceId? eventSourceId = default,
        IEnumerable<EventType>? eventTypes = default,
        ulong? eventCount = default)
    {
        var eventSequenceStorage = storage
            .GetEventStore(eventStoreName)
            .GetNamespace(namespaceName)
            .GetEventSequence(eventSequenceId);

        var events = new List<AppendedEvent>();
        if (eventCount is null or ulong.MaxValue)
        {
            using var cursor = await eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: eventSourceId, eventTypes: eventTypes);
            while (await cursor.MoveNext())
            {
                events.AddRange(cursor.Current);
            }
        }
        else
        {
            if (eventCount.Value > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(eventCount), $"Event count '{eventCount.Value}' exceeds maximum supported value '{int.MaxValue}' for reducer retrieval.");
            }

            var limit = (int)eventCount.Value;
            using var cursor = await eventSequenceStorage.GetEventsWithLimit(EventSequenceNumber.First, limit, eventSourceId: eventSourceId, eventTypes: eventTypes);
            while (await cursor.MoveNext())
            {
                events.AddRange(cursor.Current);
            }
        }

        return await ReleaseForReducer(eventStoreName, subscription, events);
    }

    async Task<List<AppendedEvent>> ReleaseForReducer(string eventStoreName, ObserverSubscription subscription, List<AppendedEvent> events)
    {
        // The same release as live delivery to a client reducer: values in the clear, erased and redacted history withheld.
        var eventTypes = storage.GetEventStore(eventStoreName).EventTypes;
        if (subscription.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            var pinnedSchemas = (await eventTypes.GetFor(subscription.EventTypes)).ToDictionary(_ => _.Type);
            return [.. await eventGenerationRelease.ReleaseForDelivery(eventStoreName, subscription.EventTypes, pinnedSchemas, events)];
        }

        var schemas = new Dictionary<EventType, EventTypeSchema>();
        await eventTypes.EnsureSchemasFor(schemas, events);
        return [.. await eventCompliance.ReleaseForDelivery(events, schemas)];
    }

    async Task<ReducerSubscriberResult> ReduceWithConnectedClient(
        ReducerId reducerId,
        ConnectionId connectionId,
        string eventStoreName,
        string namespaceName,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ExpandoObject? initialState)
    {
        var tcs = new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        reducerMediator.OnNext(
            reducerId,
            connectionId,
            eventStoreName,
            namespaceName,
            new ReduceOperation(partition, events, initialState),
            tcs);

        var reduceResult = await tcs.Task;
        if (reduceResult.ObserverResult.State != ObserverSubscriberState.Ok)
        {
            var exceptionMessage = string.Join(Environment.NewLine, reduceResult.ObserverResult.ExceptionMessages);
            throw new InvalidOperationException($"Failed to reduce read model. {exceptionMessage}".TrimEnd());
        }

        return reduceResult;
    }

    string? GetOrInferSubject(IDictionary<string, object?> instance)
    {
        if (instance.TryGetValue(WellKnownProperties.Subject, out var subject) && subject is not null)
        {
            return subject.ToString();
        }

        if (instance.TryGetValue("_id", out var identifier) && identifier is not null)
        {
            return identifier.ToString();
        }

        if (instance.TryGetValue("id", out identifier) && identifier is not null)
        {
            return identifier.ToString();
        }

        if (instance.TryGetValue("Id", out identifier) && identifier is not null)
        {
            return identifier.ToString();
        }

        return null;
    }

    Task<JsonObject> ReleaseProjectedReadModel(JsonObject readModel, JsonSchema schema, string eventStore, string @namespace, string? subject) =>
        ReleaseJsonForReadModel(eventStore, @namespace, schema, readModel, subject);

    async Task<JsonObject> ReleaseJsonForReadModel(
        string eventStore,
        string @namespace,
        JsonSchema schema,
        JsonObject readModel,
        string? preferredSubject = null,
        ReadModelChangeContext? change = null)
    {
        // A read model projected directly from stored (encrypted) events still holds its [PII] and [Encrypted]
        // fields encrypted under the resolved subject. The subject is resolved identically for one-shot and
        // observable queries — an explicit subject when the caller supplies one, otherwise inferred from the
        // document (__subject -> _id -> id) — stamped so the schema metadata manager can decrypt, then stripped
        // again so the internal marker never leaves the kernel. Sharing this between the one-shot query path and
        // the observable (Watch) path keeps them from diverging: observable queries used to skip the inference
        // entirely and streamed a __subject-less document back as ciphertext.
        //
        // The document handed in is never modified. On the observable path it belongs to the changeset the notifier
        // pushed, not to this call, so stamping bookkeeping onto it would leave an internal marker on an object
        // this method does not own.
        //
        // Kernel bookkeeping never reaches compliance: the subject lineage comes from the change (or, for a producer
        // of an earlier release and for one-shot reads, from the document) and the document is split from it first
        // (Cratis/Chronicle#3588). Watches restore an actual watermark after release, whether or not the model is
        // PII. One-shot callers retain their own watermark handling.
        var (payload, storedSubject, subjects) = ReadModelChangeBookkeeping.Split(readModel, change, schema);
        var released = payload;
        if (schema.HasSchemaMetadata())
        {
            // Persisted event lineage is authoritative; a request key is only a fallback for older state.
            var fallbackSubject = !string.IsNullOrWhiteSpace(preferredSubject) && preferredSubject != ReadModelKey.Unspecified.Value
                ? preferredSubject
                : InferSubjectFromJson(payload);
            var resolvedSubject = !string.IsNullOrWhiteSpace(storedSubject) ? storedSubject : fallbackSubject;
            released = await complianceHelper.ReleaseJson(eventStore, @namespace, schema, payload, resolvedSubject, subjects);
        }

        released.Remove(WellKnownProperties.Subject);
        released.Remove(WellKnownProperties.Subjects);
        if (change?.EventSequenceNumber.IsActualValue == true)
        {
            released[WellKnownProperties.LastHandledEventSequenceNumber] = JsonValue.Create(change.EventSequenceNumber.Value);
        }

        return released;

        static string? InferSubjectFromJson(JsonObject json)
        {
            foreach (var property in new[] { WellKnownProperties.Subject, "_id", "id", "Id" })
            {
                if (json.TryGetPropertyValue(property, out var value) && value is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var identifier))
                {
                    return identifier;
                }
            }

            return null;
        }
    }

    record ConnectedReducerContext(ReducerId ReducerId, ConnectionId ConnectionId, IEnumerable<EventType> EventTypes, ObserverSubscription Subscription);
}
