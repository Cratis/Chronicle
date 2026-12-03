// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_futures : a_persisted_futures_store
{
    Exception? _error;

    async Task Because()
    {
        await _grain.AddFuture(Future(2, 12));
        await _grain.AddFuture(Future(2, 120));
        _storage.WriteStateAsync().Returns(Task.FromException(new InvalidOperationException()));
        _error = await Catch.Exception(() => _grain.AddFuture(Future(3, 60)));
    }

    [Fact] void should_record_only_the_successful_add()
    {
        var stored = _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesStored).Single();
        stored.Value.ShouldEqual(1d);
        FuturesTelemetry.AssertIdentity(stored, FuturesTelemetry.Key);
    }

    [Fact] void should_report_pending_and_oldest_age_from_the_resulting_state()
    {
        var pending = _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesPending).Single();
        pending.Value.ShouldEqual(1d);
        FuturesTelemetry.AssertIdentity(pending, FuturesTelemetry.Key);
        _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesOldestPendingAge).Single().Value.ShouldEqual(12d);
    }

    [Fact] void should_propagate_the_failed_write() => _error.ShouldBeOfExactType<InvalidOperationException>();
}
