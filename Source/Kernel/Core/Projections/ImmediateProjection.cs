// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Orleans.Concurrency;
using Orleans.Providers;
using Orleans.Serialization.Invocation;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IImmediateProjection"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ImmediateProjection"/> class.
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> to convert between JSON and ExpandoObject.</param>
/// <param name="visibilities"><see cref="IReadModelInstanceVisibilities"/> deciding whether roots stored as uninitialized are returned.</param>
/// <param name="logger">Logger for logging.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Projections)]
[MayInterleave(nameof(IsDefinitionChangeNotification))]
public class ImmediateProjection(
    IStorage storage,
    IExpandoObjectConverter expandoObjectConverter,
    IReadModelInstanceVisibilities visibilities,
    ILogger<ImmediateProjection> logger) : Grain<ProjectionDefinition>, IImmediateProjection, INotifyProjectionDefinitionsChanged
{
    /// <summary>
    /// The maximum lifetime of a session activation without explicit dehydration.
    /// </summary>
    internal static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The one-shot, non-keep-alive session expiry timer options.
    /// </summary>
    internal static readonly GrainTimerCreationOptions SessionTimerOptions = new()
    {
        DueTime = SessionLifetime,
        Period = Timeout.InfiniteTimeSpan,
        Interleave = false,
        KeepAlive = false
    };

    IGrainTimer? _sessionExpiry;
    IEventSequenceStorage? _eventSequenceStorage;
    ImmediateProjectionKey? _projectionKey;
    ReadModelDefinition? _readModelDefinition;
    IProjection? _projection;
    ProjectionDefinition? _pendingDefinition;
    bool _readInProgress;

    /// <summary>
    /// Determines whether an incoming request is a projection definition notification.
    /// </summary>
    /// <param name="request">The incoming request.</param>
    /// <returns>Whether the request may interleave with this grain's work.</returns>
    public static bool IsDefinitionChangeNotification(IInvokable request) => request?.GetInterfaceType() == typeof(INotifyProjectionDefinitionsChanged);

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _projectionKey = ImmediateProjectionKey.Parse(this.GetPrimaryKeyString());
        _eventSequenceStorage = storage
                                    .GetEventStore(_projectionKey.EventStore)
                                    .GetNamespace(_projectionKey.Namespace)
                                    .GetEventSequence(_projectionKey.EventSequenceId);

        _projection = GrainFactory.GetGrain<IProjection>(new ProjectionKey(_projectionKey.ProjectionId, _projectionKey.EventStore));
        await _projection.SubscribeDefinitionsChanged(GetSelfGrainReference());
        if (_projectionKey.SessionId is not null)
        {
            _sessionExpiry = this.RegisterGrainTimer(
                _ =>
                {
                    DeactivateSession();
                    return Task.CompletedTask;
                },
                SessionTimerOptions);
        }
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        _sessionExpiry?.Dispose();
        _sessionExpiry = null;
        if (reason.ReasonCode == DeactivationReasonCode.ShuttingDown)
        {
            // The projection grain is deactivating with the silo too, so the call could not complete.
            logger.SkippingDefinitionUnsubscribeDuringShutdown();
            return;
        }

        if (_projection is not null)
        {
            await _projection.UnsubscribeDefinitionsChanged(GetSelfGrainReference());
        }
    }

    /// <inheritdoc/>
    public Task OnProjectionDefinitionsChanged(ProjectionDefinition definition)
    {
        // Acknowledging a notification must not invalidate the metadata held by an active read.
        // Notifications arrive in grain-turn order; only the latest one needs to be applied on exit.
        if (_readInProgress)
        {
            _pendingDefinition = definition;
        }
        else
        {
            ApplyDefinition(definition);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<ProjectionResult> GetModelInstance()
    {
        using var scope = logger.BeginImmediateProjectionScope(_projectionKey!.ProjectionId, _projectionKey!);

        logger.GettingModelInstance();

        _readInProgress = true;
        try
        {
            // The Projection grain is the single, authoritative holder of the definition. The snapshot taken at activation
            // and the change notifications after it can both miss a registration, so every read resolves the current one.
            var current = await _projection!.GetDefinition();
            if (current?.ReadModel is not null)
            {
                State = current;
            }

            if (State.ReadModel is null)
            {
                // Neither this activation nor the Projection grain has a definition: the projection is not registered.
                // Preserve the documented null contract for a read model that was never created instead of throwing.
                logger.NoDefinitionSetYet();
                return ProjectionResult.Empty;
            }

            var readModelKey = new ReadModelGrainKey(State.ReadModel, _projectionKey.EventStore);
            var readModel = GrainFactory.GetGrain<IReadModel>(readModelKey);
            _readModelDefinition = await readModel.GetDefinition();
            var eventTypes = await _projection!.GetEventTypes();
            var modelKey = _projectionKey.ReadModelKey.IsSpecified ? (EventSourceId)_projectionKey.ReadModelKey.Value : null!;
            var streamScope = _projectionKey.StreamScope;
            using var cursor = await _eventSequenceStorage!.GetFromSequenceNumber(
                EventSequenceNumber.First,
                streamScope?.EventSourceId ?? modelKey,
                eventSourceType: streamScope?.EventSourceType,
                eventStreamType: streamScope?.EventStreamType,
                eventStreamId: streamScope?.EventStreamId,
                eventTypes: eventTypes);
            var projectedEventsCount = 0;
            var lastHandledEventSequenceNumber = EventSequenceNumber.Unavailable;
            var state = GetInitialState();
            while (await cursor.MoveNext())
            {
                if (!cursor.Current.Any())
                {
                    continue;
                }

                var events = cursor.Current.ToArray();
                var result = await HandleEvents(state, events);
                projectedEventsCount += result.ProjectedEventsCount;
                state = result.State;

                lastHandledEventSequenceNumber = events[^1].Context.SequenceNumber;
            }

            var visibility = await visibilities.GetFor(_projectionKey.EventStore, _projectionKey.Namespace, _readModelDefinition!);
            if (!HasInitializedModel(state, visibility))
            {
                return ProjectionResult.Empty with
                {
                    ProjectedEventsCount = projectedEventsCount,
                    LastHandledEventSequenceNumber = lastHandledEventSequenceNumber
                };
            }

            var jsonObject = ReadModelSubjects.CopyToJson(state.Model, expandoObjectConverter.ToJsonObject(state.Model, _readModelDefinition!.GetSchemaForLatestGeneration()));
            return new(jsonObject, projectedEventsCount, lastHandledEventSequenceNumber);
        }
        catch (Exception ex)
        {
            logger.FailedGettingModelInstance(ex);
            throw;
        }
        finally
        {
            _readInProgress = false;
            if (_pendingDefinition is { } pending)
            {
                _pendingDefinition = null;
                ApplyDefinition(pending);
            }
        }
    }

    /// <inheritdoc/>
    public Task Dehydrate()
    {
        DeactivateSession();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Applies a projection definition and invalidates the cached read model metadata.
    /// </summary>
    /// <param name="definition">The definition to apply.</param>
    protected virtual void ApplyDefinition(ProjectionDefinition definition)
    {
        State = definition;
        _readModelDefinition = null;
    }

    /// <summary>
    /// Gets this grain as a reference that can receive projection definition changes.
    /// </summary>
    /// <returns>The observer reference for this grain.</returns>
    protected virtual INotifyProjectionDefinitionsChanged GetSelfGrainReference() => this.AsReference<INotifyProjectionDefinitionsChanged>();

    /// <summary>
    /// Requests deactivation of this session after its current work completes.
    /// </summary>
    protected virtual void DeactivateSession() => DeactivateOnIdle();

    static bool HasInitializedModel(SingleReadModelProjectionState state, ReadModelInstanceVisibility visibility) =>
        state.Exists && (state.IsInitialized || visibility == ReadModelInstanceVisibility.IncludeUninitialized);

    SingleReadModelProjectionState GetInitialState()
    {
        // Preserve the definition's eager seed and presence decision for a never-created instance.
        var model = State.InitialModelState is not null
            ? expandoObjectConverter.ToExpandoObject(State.InitialModelState.ToJsonObject(), _readModelDefinition!.GetSchemaForLatestGeneration())
            : new ExpandoObject();
        var exists = ((IDictionary<string, object?>)model).Count > 0;
        return new(model, exists, exists);
    }

    async Task<(int ProjectedEventsCount, SingleReadModelProjectionState State, EventSequenceNumber Tail)> HandleEvents(SingleReadModelProjectionState initialState, AppendedEvent[] events)
    {
        var projectionKey = new ProjectionKey(_projectionKey!.ProjectionId, _projectionKey!.EventStore);
        var projectionGrain = GrainFactory.GetGrain<IProjection>(projectionKey);

        var eventsWithSequenceNumber = events.Where(_ => _.Context.SequenceNumber != EventSequenceNumber.Unavailable).ToArray();
        var eventSequenceNumber = eventsWithSequenceNumber.Length > 0
            ? eventsWithSequenceNumber[^1].Context.SequenceNumber
            : EventSequenceNumber.Unavailable;

        var state = await projectionGrain.FoldForSingleReadModel(_projectionKey!.Namespace, initialState, events);

        var projectedEventsCount = events.Count(_ => _ is not null);

        return (projectedEventsCount, state, eventSequenceNumber);
    }
}
