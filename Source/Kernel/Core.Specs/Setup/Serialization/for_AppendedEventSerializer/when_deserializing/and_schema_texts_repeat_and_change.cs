// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Setup.Serialization.for_AppendedEventSerializer.when_deserializing;

public class and_schema_texts_repeat_and_change : given.a_serializer_for_appended_events
{
    readonly List<(int Count, int TagCount)> _measurements = [];
    byte[] _first;
    byte[] _second;

    void Establish()
    {
        SchemaLookupReturns();
        _first = Serialize(AnEvent());
        _schema = _schema with { Schema = JsonSchema.FromJson("{\"type\":\"object\",\"description\":\"changed\"}") };
        _second = Serialize(AnEvent());
    }

    void Because()
    {
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) &&
                instrument is ObservableGauge<int> &&
                instrument.Name == WellKnownMetricNames.SerializationAppendedEventSchemas)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, count, tags, _) => _measurements.Add((count, tags.Length)));
        listener.Start();

        listener.RecordObservableInstruments();
        foreach (var payload in new[] { _first, _first, _second })
        {
            _serializer.Deserialize<AppendedEvent>(payload);
            listener.RecordObservableInstruments();
        }
    }

    [Fact] void should_count_each_distinct_decoded_schema_text_once() => _measurements.Select(measurement => measurement.Count).ShouldEqual([0, 1, 1, 2]);
    [Fact] void should_not_attach_attributes_to_the_measurements() => _measurements.Sum(measurement => measurement.TagCount).ShouldEqual(0);
}
