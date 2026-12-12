// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Storage.EventSequences.for_MaterializedEventCursor;

public class when_moving_next_with_a_read_batch_recorder
{
    [Theory]
    [InlineData(nameof(IEventSequenceStorage.GetPage), nameof(IEventSequenceStorage.GetPage))]
    [InlineData("arbitrary operation", "other")]
    async Task should_record_one_nonempty_batch_with_only_the_bounded_tags(string operation, string expectedOperation)
    {
        using var meter = new Meter(WellKnown.MeterName);
        using var listener = new MeterListener();
        var measurements = new List<(int Value, Dictionary<string, object?> Tags)>();
        listener.InstrumentPublished = (instrument, publishedBy) =>
        {
            if (instrument.Meter == meter && instrument.Name == WellKnownMetricNames.StorageEventReadBatchEvents)
            {
                publishedBy.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, value, tags, _) => measurements.Add((value, tags.ToArray().ToDictionary())));
        listener.Start();
        using var cursor = new MaterializedEventCursor([
            new(EventContext.Empty with { SequenceNumber = 1 }, new ExpandoObject()),
            new(EventContext.Empty with { SequenceNumber = 2 }, new ExpandoObject())])
        {
            ReadBatchMetrics = new(meter),
            ReadOperation = operation,
            StorageKind = EventReadBatchMetrics.Sql
        };

        await cursor.MoveNext();
        await cursor.MoveNext();

        var (value, tags) = measurements.Single();
        value.ShouldEqual(2);
        tags.Count.ShouldEqual(2);
        tags[WellKnownTelemetryAttributes.StorageReadOperation].ShouldEqual(expectedOperation);
        tags[WellKnownTelemetryAttributes.StorageKind].ShouldEqual("sql");
    }
}
