// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>Captures the retry's starting position before any delivery can change it.</content>
public partial class HandleEventsForPartition
{
    /// <summary>
    /// Decides whether the retry needs a starting position. A retry of a partition that failed in a replay rebuilds like
    /// the replay did, so it never refuses a write and needs no position. It carries the epoch of the replay, bounded or not.
    /// </summary>
    /// <param name="state">The state of the job step.</param>
    /// <param name="subscription">The subscription the events are handled for.</param>
    /// <returns>True if the retry position must be captured.</returns>
    static bool ShouldCaptureRetryPosition(HandleEventsForPartitionState state, ObserverSubscription subscription) =>
        state.RetriesFailedPartition == true && state.ReplayEpoch is null && !state.RetryPositionCaptured &&
        (subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber)) ||
         subscription.SubscriberType.IsAssignableTo(typeof(IProjectionObserverSubscriber)));

    static void SetCapturedPosition(HandleEventsForPartitionState state, EventSequenceNumber? position)
    {
        state.RetryPositionCaptured = true;
        state.RetryPosition = position;
    }

    async Task<bool> CaptureRetryPosition(HandleEventsForPartitionState currentState, ObserverSubscription subscription, CancellationToken cancellationToken)
    {
        var position = await ReadRetryPosition(currentState, subscription, cancellationToken);
        var written = await TryInvokeOnActivation(WritePosition, cancellationToken);
        if (written.TryGetError(out _)) return false;

        SetCapturedPosition(currentState, position);
        return true;

        async Task WritePosition()
        {
            SetCapturedPosition(State, position);
            try
            {
                var result = await WriteStateAsync();
                result.RethrowError();
            }
            catch
            {
                State.RetryPositionCaptured = false;
                State.RetryPosition = null;
                throw;
            }
        }
    }

    async Task<EventSequenceNumber?> ReadRetryPosition(HandleEventsForPartitionState currentState, ObserverSubscription subscription, CancellationToken cancellationToken)
    {
        if (options?.Value.ReadModels.GuardSinkWritesOnWatermark == false || sinkProvenance is null) return null;

        var observer = currentState.ObserverKey;
        var eventStore = storage.GetEventStore(observer.EventStore);
        var target = subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber))
            ? await ResolveReducerTarget(observer, eventStore)
            : await ResolveProjectionTarget(observer, eventStore, cancellationToken);
        if (target is not { } resolved) return null;

        var (readModel, scope) = resolved;
        var sinkNamespace = scope == ProjectionScope.Global ? EventStoreNamespaceName.NotSet : observer.Namespace;
        await sinkProvenance.EnsureReadable(observer.EventStore, sinkNamespace, readModel);
        var sink = await eventStore.GetNamespace(sinkNamespace).Sinks.GetFor(readModel);
        var position = await sink.GetLastHandledPosition(currentState.Partition);
        return position is { Outcome: LastHandledPositionOutcome.Position, SequenceNumber.IsActualValue: true }
            ? position.SequenceNumber
            : null;
    }

    async Task<(ReadModelDefinition ReadModel, ProjectionScope Scope)?> ResolveReducerTarget(ObserverKey observer, IEventStoreStorage eventStore)
    {
        if (!await eventStore.Reducers.Has(observer.ObserverId.Value)) return null;
        var definition = await eventStore.Reducers.Get(observer.ObserverId.Value);
        return (await GetReadModel(definition.ReadModel, observer), ProjectionScope.Namespaced);
    }

    async Task<(ReadModelDefinition ReadModel, ProjectionScope Scope)?> ResolveProjectionTarget(ObserverKey observer, IEventStoreStorage eventStore, CancellationToken cancellationToken)
    {
        if (projectionFactory is null || !await eventStore.Projections.Has(observer.ObserverId)) return null;
        var definition = await eventStore.Projections.Get(observer.ObserverId);
        var readModel = await GetReadModel(definition.ReadModel, observer);
        EngineProjection projection;
        try
        {
            projection = await projectionFactory.Create(observer.EventStore, observer.Namespace, definition, readModel);
        }
        catch (Exception error) when (error is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // The subscriber can keep using its already built pipeline when an extra build here fails.
            logger.RetryPositionProjectionUnavailable(error.GetType().Name);
            return null;
        }

        return projection.IsEventSourceKeyed && !projection.SupportsFencedGlobalWrites && projection.Graph is null
            ? (projection.ReadModel, projection.Scope)
            : null;
    }

    Task<ReadModelDefinition> GetReadModel(ReadModelIdentifier identifier, ObserverKey observer) =>
        _grainFactory.GetGrain<IReadModel>(new ReadModelGrainKey(identifier, observer.EventStore)).GetDefinition();
}
