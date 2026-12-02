// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Memory;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// Publishes process memory instruments when the silo starts, independently of the reducer memory budget.
/// </summary>
/// <param name="meter">The silo's Chronicle meter.</param>
internal sealed class ProcessMemoryMetricsStartup([FromKeyedServices(WellKnown.MeterName)] IMeter<MemoryBudget> meter) : ILifecycleParticipant<ISiloLifecycle>
{
    /// <inheritdoc/>
    public void Participate(ISiloLifecycle lifecycle) =>
        lifecycle.Subscribe(nameof(ProcessMemoryMetricsStartup), ServiceLifecycleStage.First, _ =>
        {
            ProcessMemoryMetrics.Register(meter.ActualMeter);
            return Task.CompletedTask;
        });
}
