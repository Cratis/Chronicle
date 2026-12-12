// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeExplain;

public class when_capturing_a_mongo_read
{
    [Fact]
    async Task should_keep_the_filter_after_the_driver_disposes_the_raw_command()
    {
        var capture = new MongoShapeCapture();
        var result = await capture.Observe("fixture", "events", () =>
        {
            var filter = new BsonDocument("type", "rare");
            var command = new BsonDocument { ["find"] = "events", ["filter"] = filter, ["$db"] = "fixture", ["lsid"] = new BsonDocument() };
            using var raw = new RawBsonDocument(command.ToBson());
            var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
            capture.Record(new("find", raw, new DatabaseNamespace("fixture"), null, 1, connection, null));
            return Task.CompletedTask;
        });
        Assert.NotNull(result);
        Assert.Equal(new BsonDocument { ["find"] = "events", ["filter"] = new BsonDocument("type", "rare") }, result.Command);
    }
}
