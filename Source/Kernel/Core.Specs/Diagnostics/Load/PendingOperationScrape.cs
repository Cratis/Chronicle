// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;

namespace Cratis.Chronicle.Diagnostics.Load;

internal static class PendingOperationScrape
{
    internal static Sample[] Read(Meter meter)
    {
        var samples = new List<Sample>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter == meter && instrument.Name == WellKnownMetricNames.GrainCallsPendingByOperation)
            {
                current.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, count, tags, _) =>
        {
            var values = tags.ToArray().ToDictionary(_ => _.Key, _ => _.Value as string);
            samples.Add(new(
                values[WellKnownTelemetryAttributes.GrainMethod]!,
                values[WellKnownTelemetryAttributes.GrainCaller]!,
                values.GetValueOrDefault(WellKnownTelemetryAttributes.EventStoreName),
                count));
        });
        listener.Start();
        listener.RecordObservableInstruments();
        return [.. samples];
    }

    internal readonly record struct Sample(string Method, string Caller, string? EventStore, int Count);
}
