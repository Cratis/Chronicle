// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>Captures the retry's starting position before any delivery can change it.</content>
public partial class HandleEventsForPartition
{
    static bool ShouldCaptureRetryPosition(HandleEventsForPartitionState state, ObserverSubscription subscription) =>
        state.RetriesFailedPartition == true && !state.RetryPositionCaptured &&
        (subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber)) ||
         subscription.SubscriberType.IsAssignableTo(typeof(IProjectionObserverSubscriber)));

    async Task<bool> CaptureRetryPosition(HandleEventsForPartitionState currentState, ObserverSubscription subscription, CancellationToken cancellationToken)
    {
        var position = await ReadRetryPosition(currentState, subscription);
        var written = await TryInvokeOnActivation(async () =>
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
                State.RetryPositionDestination = null;
                State.RetryPosition = null;
                throw;
            }
        }, cancellationToken);
        if (written.TryGetError(out _)) return false;

        SetCapturedPosition(currentState, position);
        return true;
    }

    static void SetCapturedPosition(HandleEventsForPartitionState state, RetryPosition? position)
    {
        state.RetryPositionCaptured = true;
        state.RetryPositionDestination = position?.Destination;
        state.RetryPosition = position?.Position;
    }

    async Task<RetryPosition?> ReadRetryPosition(HandleEventsForPartitionState currentState, ObserverSubscription subscription)
    {
        if (options?.Value.ReadModels.GuardSinkWritesOnWatermark == false || sinkProvenance is null) return null;

        var observer = currentState.ObserverKey;
        var eventStore = storage.GetEventStore(observer.EventStore);
        var target = subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber))
            ? await ResolveReducerTarget(observer, eventStore)
            : await ResolveProjectionTarget(observer, eventStore);
        if (target is not { } resolved) return null;

        var (readModel, scope, fingerprint) = resolved;
        var sinkNamespace = scope == ProjectionScope.Global ? EventStoreNamespaceName.NotSet : observer.Namespace;
        await sinkProvenance.EnsureReadable(observer.EventStore, sinkNamespace, readModel);
        var sink = await eventStore.GetNamespace(sinkNamespace).Sinks.GetFor(readModel);
        var position = await sink.GetLastHandledPosition(currentState.Partition);
        return position.Outcome switch
        {
            LastHandledPositionOutcome.Position when position.SequenceNumber.IsActualValue => new(RetryPosition.DestinationOf(readModel, scope, fingerprint), position.SequenceNumber),
            LastHandledPositionOutcome.NoRow => new(RetryPosition.DestinationOf(readModel, scope, fingerprint), null),
            _ => new(null, null)
        };
    }

    async Task<(ReadModelDefinition ReadModel, ProjectionScope Scope, string? Fingerprint)?> ResolveReducerTarget(ObserverKey observer, IEventStoreStorage eventStore)
    {
        if (!await eventStore.Reducers.Has(observer.ObserverId.Value)) return null;
        var definition = await eventStore.Reducers.Get(observer.ObserverId.Value);
        return (await GetReadModel(definition.ReadModel, observer), ProjectionScope.Namespaced, null);
    }

    async Task<(ReadModelDefinition ReadModel, ProjectionScope Scope, string? Fingerprint)?> ResolveProjectionTarget(ObserverKey observer, IEventStoreStorage eventStore)
    {
        if (projectionFactory is null || !await eventStore.Projections.Has(observer.ObserverId)) return null;
        var definition = await eventStore.Projections.Get(observer.ObserverId);
        var readModel = await GetReadModel(definition.ReadModel, observer);
        var projection = await projectionFactory.Create(observer.EventStore, observer.Namespace, definition, readModel);
        return projection.IsEventSourceKeyed && !projection.SupportsFencedGlobalWrites && projection.Graph is null
            ? (projection.ReadModel, projection.Scope, projection.DefinitionFingerprint)
            : null;
    }

    Task<ReadModelDefinition> GetReadModel(ReadModelIdentifier identifier, ObserverKey observer) =>
        _grainFactory.GetGrain<IReadModel>(new ReadModelGrainKey(identifier, observer.EventStore)).GetDefinition();
}
