// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Orleans.Providers;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionFutures"/>.
/// </summary>
/// <param name="metrics">The futures metrics recorder.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ProjectionFutures)]
public class ProjectionFutures(ProjectionFuturesMetrics? metrics = null) : Grain<ProjectionFuturesState>, IProjectionFutures
{
    ProjectionFuturesKey? _metricsKey;

    ProjectionFuturesKey MetricsKey => _metricsKey ??= ProjectionFuturesKey.Parse(this.GetPrimaryKeyString());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetFutures() =>
        Task.FromResult<IEnumerable<ProjectionFuture>>(State.Futures);

    /// <inheritdoc/>
    public Task<int> AddFuture(ProjectionFuture future) => AddFuture(future, pinned: false);

    /// <inheritdoc/>
    public Task<int> AddPinnedFuture(ProjectionFuture future) => AddFuture(future, pinned: true);

    /// <inheritdoc/>
    public async Task ResolveFuture(ProjectionFutureId futureId)
    {
        var future = State.Futures.FirstOrDefault(f => f.Id == futureId);
        var previousState = State;
        if (future is not null)
        {
            State.ResolvedFutures.Add(future);
        }

        try
        {
            await WriteStateAsync();
            if (future is not null)
            {
                State.Futures.Remove(future);
            }
        }
        catch
        {
            State = previousState;
            throw;
        }
        finally
        {
            State.ResolvedFutures.Clear();
        }

        if (future is not null)
        {
            Record(static (recorder, key, futures) => recorder.Resolved(key, futures));
        }
    }

    async Task<int> AddFuture(ProjectionFuture future, bool pinned)
    {
        if (State.Futures.Any(f => f.Event.Context.SequenceNumber == future.Event.Context.SequenceNumber &&
            (!pinned || f.Event.Context.EventType == future.Event.Context.EventType)))
        {
            return State.Futures.Count;
        }

        var previousState = State;
        State.AddedFutures.Add(future);
        try
        {
            await WriteStateAsync();
            State.Futures.Add(future);
        }
        catch
        {
            State = previousState;
            throw;
        }
        finally
        {
            State.AddedFutures.Clear();
        }

        Record(static (recorder, key, futures) => recorder.Stored(key, futures));
        return State.Futures.Count;
    }

    void Record(Action<ProjectionFuturesMetrics, ProjectionFuturesKey, IEnumerable<ProjectionFuture>> record)
    {
        if (metrics is null)
        {
            return;
        }

        try
        {
            record(metrics, MetricsKey, State.Futures);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Metrics are observation only and must not fail a persisted change.
        }
    }
}
