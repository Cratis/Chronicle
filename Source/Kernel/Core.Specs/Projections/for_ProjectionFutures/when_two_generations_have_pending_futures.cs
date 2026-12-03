// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Generations;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_two_generations_have_pending_futures : a_persisted_futures_store
{
    async Task Because()
    {
        var generation = MaterializationGenerationIdentity.For(FuturesTelemetry.Key.ProjectionId, 2U, "Model");
        var secondKey = FuturesTelemetry.Key with { ProjectionId = generation.ObserverId.Value };
        var (second, _) = await CreateStore(_telemetry, secondKey);
        await _grain.AddFuture(Future(2, 20));
        await second.AddFuture(Future(3, 10));
    }

    [Fact] void should_report_distinct_pending_series()
    {
        var pending = _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesPending);
        pending.Length.ShouldEqual(2);
        pending[0].Tags["cratis.chronicle.projection.id"].ShouldNotEqual(pending[1].Tags["cratis.chronicle.projection.id"]);
    }
}
