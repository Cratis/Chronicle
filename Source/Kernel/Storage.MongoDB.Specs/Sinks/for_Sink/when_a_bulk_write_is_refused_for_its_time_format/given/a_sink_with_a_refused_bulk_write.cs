// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reflection;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_bulk_write_is_refused_for_its_time_format.given;

/// <summary>
/// A sink whose first bulk write is refused by validation at its second operation.
/// </summary>
public class a_sink_with_a_refused_bulk_write : for_Sink.given.a_sink_choosing_its_time_mode
{
    protected readonly Key _thirdKey = new("third", ArrayIndexers.NoIndexers);
    protected readonly List<(int Operations, BulkWriteOptions? Options)> _attempts = [];

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        _primary.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => Write(call.ArgAt<IEnumerable<WriteModel<BsonDocument>>>(0).ToArray(), call.ArgAt<BulkWriteOptions>(1)));
    }

    /// <summary>
    /// Changes what the database holds or answers at the moment the write is refused.
    /// </summary>
    protected virtual void WhenRefusing() => Holds(Primary, TimeOfDayFormat.Text);

    protected async Task QueueOperations()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
        await _sink.ApplyChanges(_secondKey, Changes(2), 2UL);
        await _sink.ApplyChanges(_thirdKey, Changes(3), 3UL);
        await _sink.ApplyChanges(_secondKey, Changes(4), 4UL);
    }

    protected static string[] Described(IEnumerable<FailedPartition> failures) => failures
        .Select(failure => $"{failure.EventSourceId.Value}:{failure.EventSequenceNumber.Value}")
        .Order(StringComparer.Ordinal)
        .ToArray();

    Task<BulkWriteResult<BsonDocument>> Write(WriteModel<BsonDocument>[] requests, BulkWriteOptions? options)
    {
        _attempts.Add((requests.Length, options));
        if (_attempts.Count > 1)
        {
            return Task.FromResult<BulkWriteResult<BsonDocument>>(new BulkWriteResult<BsonDocument>.Acknowledged(requests.Length, 0, 0, 0, 0, requests, []));
        }

        WhenRefusing();
        var error = (BulkWriteError)Activator.CreateInstance(typeof(BulkWriteError), BindingFlags.Instance | BindingFlags.NonPublic, null, [1, ServerErrorCategory.Uncategorized, 121, "Document failed validation", new BsonDocument()], null)!;
        var result = new BulkWriteResult<BsonDocument>.Acknowledged(requests.Length, 0, 0, 0, 0, requests[..2], []);
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        throw new MongoBulkWriteException<BsonDocument>(connection, result, [error], null, requests[2..]);
    }
}
