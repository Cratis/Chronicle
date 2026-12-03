// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Net;
using System.Reflection;
using Cratis.Chronicle.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_recording_the_permitted_tags : Specification
{
    [Fact]
    void should_bound_cardinality_and_not_publish_unrecognized_values()
    {
        using var meter = new Meter(nameof(when_recording_the_permitted_tags));
        using var measurements = new TelemetryMeasurements(meter);
        var telemetry = new MongoDBCommandTelemetry(meter, TimeProvider.System);
        var cluster = Substitute.For<ICluster>();
        cluster.ClusterId.Returns(new ClusterId());
        MongoDBCollectionClassification.TrackCluster(new ClusterOpeningEvent(cluster.ClusterId, new()));
        var client = Substitute.For<IMongoClient>();
        client.Cluster.Returns(cluster);
        var database = Substitute.For<IMongoDatabase>();
        database.Client.Returns(client);
        database.DatabaseNamespace.Returns(new DatabaseNamespace("private-db"));
        MongoDBCollectionClassification.Register(database, "private-sequence", "event-sequence");
        MongoDBCollectionClassification.Register(database, "private-read-model", "read-model");
        var connection = new ConnectionId(new ServerId(cluster.ClusterId, new DnsEndPoint("localhost", 27017)));
        var knownCollections = typeof(WellKnownCollectionNames).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Distinct()
            .ToArray();
        string[] commands = ["find", "getMore", "insert", "update", "delete", "findAndModify", "aggregate", "count", "distinct", "createIndexes", "private-command"];
        var request = 0;
        foreach (var command in commands)
        {
            foreach (var collection in knownCollections.Concat(["private-sequence", "private-read-model", "private-collection"]))
            {
                var document = command == "getMore"
                    ? new BsonDocument { { "getMore", 1L }, { "collection", collection } }
                    : new BsonDocument(command, collection);
                telemetry.Started(new CommandStartedEvent(command, document, database.DatabaseNamespace, null, ++request, connection));
                telemetry.Succeeded(new CommandSucceededEvent(command, new BsonDocument("secret", "private-reply"), database.DatabaseNamespace, null, request, connection, TimeSpan.Zero));
            }
        }

        var series = measurements.For(MongoDBCommandTelemetry.CommandDuration)
            .Select(sample => ((string)sample.Tags[MongoDBCommandTelemetry.CommandTag], (string)sample.Tags[MongoDBCommandTelemetry.CollectionTag]))
            .ToHashSet();
        series.Count.ShouldEqual(((commands.Length - 1) * (knownCollections.Length + 3)) + 1);
        (series.Count < new Telemetry { MongoDBCommandMetrics = true }.MetricSeriesLimit).ShouldBeTrue();
        series.Contains(("getMore", "event-sequence")).ShouldBeTrue();
        series.Contains(("getMore", "read-model")).ShouldBeTrue();
        series.Contains(("other", "other")).ShouldBeTrue();
        measurements.For(MongoDBCommandTelemetry.CommandDuration)
            .All(sample => sample.Tags.Count == 2 && sample.Tags.Values.All(value => !((string)value).StartsWith("private-", StringComparison.Ordinal)))
            .ShouldBeTrue();
    }
}
