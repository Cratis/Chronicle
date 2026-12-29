// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Releases;
using Orleans.Core;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

/// <summary>
/// The grain holds a future in the form that carries its event. That form is stored without its event sequence.
/// </summary>
public class a_copy_without_a_sequence : Specification
{
    protected static readonly EventType _eventType = new("child", 1);
    protected ProjectionFuture _copy;
    protected ProjectionFutures _grain;
    protected IStorage<ProjectionFuturesState> _storage;
    protected List<string> _writes = [];
    protected bool _removalFails;
    readonly FuturesTelemetry _telemetry = new();

    async Task Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        (_grain, _storage) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: releases);
        _copy = CreateFuture("source", _eventType) with { EventSequenceId = null };
        await _grain.AddFuture(_copy);

        _storage.When(storage => storage.WriteStateAsync()).Do(_ =>
        {
            if (_removalFails && _storage.State.ResolvedFutures.Count > 0) throw new RemovalFailed();
            _writes.AddRange(_storage.State.AddedFutures.Select(future => $"save {future.Id}"));
            _writes.AddRange(_storage.State.ResolvedFutures.Select(future => $"remove {future.Id}"));
        });
    }

    void Destroy() => _telemetry.Dispose();

    protected static ProjectionFuture CreateFuture(EventSourceId eventSourceId, EventType eventType)
    {
        var future = a_persisted_futures_store.Future(1, 0);
        return future with
        {
            EventSequenceId = EventSequenceId.Log,
            Event = future.Event with { Context = future.Event.Context with { EventSourceId = eventSourceId, EventType = eventType } }
        };
    }

    protected Task<int> Add(ProjectionFuture future, bool pinned, bool asReference)
    {
        if (asReference) return _grain.AddFutureReference(future with { IsReference = true }, pinned);
        return pinned ? _grain.AddPinnedFuture(future) : _grain.AddFuture(future);
    }

    protected async Task<IEnumerable<ProjectionFutureId>> HeldFutures() =>
        (await _grain.GetFuturesWithReferences()).Select(future => future.Id).ToArray();

    sealed class RemovalFailed() : Exception("The future cannot be removed");
}
