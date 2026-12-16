// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Net;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;

public class command_events : Specification
{
    protected const string DatabaseName = "reporting";
    protected static readonly TimeSpan DefaultThreshold = TimeSpan.FromSeconds(1);
    protected static readonly TimeSpan ReportInterval = TimeSpan.FromMinutes(1);

    readonly ConnectionId _connection = new(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
    readonly DatabaseNamespace _database = new(DatabaseName);
    int _request;
    Meter _meter = null!;

    private protected ManualTime Time { get; } = new();

    private protected RecordingLogger Logger { get; } = new();

    private protected MongoDBCommandTelemetry Telemetry { get; set; } = null!;

    void Establish() => _meter = new Meter(GetType().FullName!);

    void Destroy() => _meter.Dispose();

    protected void ConfigureTelemetry(TimeSpan threshold) => Telemetry = new(_meter, Time, Logger, threshold, ReportInterval);

    protected int Start(string command = "find", string collection = WellKnownCollectionNames.Administrators, BsonDocument? contents = null)
    {
        Telemetry.Started(new CommandStartedEvent(command, contents ?? new BsonDocument(command, collection), _database, null, ++_request, _connection));
        return _request;
    }

    protected void Succeed(int request, TimeSpan duration, string command = "find", BsonDocument? reply = null) =>
        Telemetry.Succeeded(new CommandSucceededEvent(command, reply ?? new BsonDocument(), _database, null, request, _connection, duration));

    protected void Fail(int request, TimeSpan duration) =>
        Telemetry.Failed(new CommandFailedEvent("find", _database, new InvalidOperationException("private driver error"), null, request, _connection, duration));
}
