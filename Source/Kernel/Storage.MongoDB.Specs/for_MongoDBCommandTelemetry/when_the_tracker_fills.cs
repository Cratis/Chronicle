// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_the_tracker_fills : Specification
{
    [Fact]
    void should_keep_the_oldest_start_without_inventing_completions()
    {
        using var meter = new Meter(nameof(when_the_tracker_fills));
        using var measurements = new TelemetryMeasurements(meter);
        var time = new ManualTime();
        var telemetry = new MongoDBCommandTelemetry(meter, time, capacity: 1);
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var database = new DatabaseNamespace("sensitive-db");
        var query = new BsonDocument("find", WellKnownCollectionNames.Administrators);

        telemetry.Started(new CommandStartedEvent("find", query, database, null, 1, connection));
        time.Timestamp = 5000;
        telemetry.Started(new CommandStartedEvent("find", query, database, null, 2, connection));
        time.Timestamp = 6000;
        measurements.RefreshGauges();

        measurements.For(MongoDBCommandTelemetry.CommandDuration).Length.ShouldEqual(0);
        measurements.For(MongoDBCommandTelemetry.CommandFailures).Length.ShouldEqual(0);
        measurements.For(MongoDBCommandTelemetry.TrackingOverflow).Single().Value.ShouldEqual(1d);
        measurements.For(MongoDBCommandTelemetry.TrackedCommands).Single().Value.ShouldEqual(1d);
        measurements.For(MongoDBCommandTelemetry.OldestCommandAge).Single().Value.ShouldEqual(6000d);
        measurements.For(MongoDBCommandTelemetry.OldestCommandAge).Single().Tags.Count.ShouldEqual(0);

        measurements.Clear();
        telemetry.Succeeded(new CommandSucceededEvent("find", new BsonDocument(), database, null, 2, connection, TimeSpan.FromMilliseconds(2)));
        measurements.RefreshGauges();
        measurements.For(MongoDBCommandTelemetry.CommandDuration).Single().Tags[MongoDBCommandTelemetry.CollectionTag].ShouldEqual("other");
        measurements.For(MongoDBCommandTelemetry.TrackedCommands).Single().Value.ShouldEqual(1d);

        measurements.Clear();
        telemetry.Succeeded(new CommandSucceededEvent("find", new BsonDocument(), database, null, 1, connection, TimeSpan.FromMilliseconds(3)));
        measurements.RefreshGauges();
        measurements.For(MongoDBCommandTelemetry.CommandDuration).Single().Value.ShouldEqual(3d);
        measurements.For(MongoDBCommandTelemetry.TrackedCommands).Single().Value.ShouldEqual(0d);
        measurements.For(MongoDBCommandTelemetry.OldestCommandAge).Single().Value.ShouldEqual(0d);
    }

    sealed class ManualTime : TimeProvider
    {
        public long Timestamp { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Timestamp;
    }
}
