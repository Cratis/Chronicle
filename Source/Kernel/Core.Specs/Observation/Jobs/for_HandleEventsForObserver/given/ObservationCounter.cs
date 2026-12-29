// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Metrics;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

/// <summary>
/// Counts the successful observations a job step records on its own meter.
/// </summary>
public sealed class ObservationCounter : IDisposable
{
    readonly Meter _meter = new($"job-step-observations-{Guid.NewGuid():N}");
    readonly MeterListener _listener = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ObservationCounter"/> class and starts listening.
    /// </summary>
    /// <param name="silo">The <see cref="TestKitSilo"/> the job step is created in.</param>
    public ObservationCounter(TestKitSilo silo)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter)) listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<int>((_, value, _, _) => Total += value);
        _listener.Start();
        silo.AddKeyedService<IMeter<Observer>>(WellKnown.MeterName, new Meter<Observer>(_meter));
    }

    /// <summary>
    /// Gets the number of successful observations recorded.
    /// </summary>
    public int Total { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _listener.Dispose();
        _meter.Dispose();
    }
}
