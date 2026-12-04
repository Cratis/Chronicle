// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_removing_futures : a_persisted_futures_store
{
    readonly ProjectionFuture _oldest = Future(2, 20);
    readonly ProjectionFuture _newest = Future(3, 10);
    Exception? _error;

    async Task Establish()
    {
        await _grain.AddFuture(_oldest);
        await _grain.AddFuture(_newest);
        _storage.WriteStateAsync().Returns(Task.FromException(new InvalidOperationException()));
        _error = await Catch.Exception(() => _grain.ResolveFuture(_oldest.Id));
        _storage.WriteStateAsync().Returns(Task.CompletedTask);
    }

    async Task Because()
    {
        await _grain.ResolveFuture(_oldest.Id);
        await _grain.ResolveFuture(_newest.Id);
    }

    [Fact] void should_record_only_successful_removals()
    {
        _error.ShouldBeOfExactType<InvalidOperationException>();
        var resolved = _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesResolved);
        resolved.Select(reading => reading.Value).ShouldEqual([1d, 1d]);
        foreach (var reading in resolved) FuturesTelemetry.AssertIdentity(reading, FuturesTelemetry.Key);
    }

    [Fact] void should_refresh_pending_metrics_without_a_read_and_reset_on_the_final_removal()
    {
        _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesPending).Select(reading => reading.Value).ShouldEqual([1d, 2d, 1d, 0d]);
        _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesOldestPendingAge).Select(reading => reading.Value).ShouldEqual([20d, 20d, 10d, 0d]);
    }
}
