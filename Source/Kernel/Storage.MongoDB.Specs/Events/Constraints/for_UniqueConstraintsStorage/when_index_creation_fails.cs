// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_UniqueConstraintsStorage;

public class when_index_creation_fails : given.controllable_unique_constraint_indexes
{
    [Theory]
    [InlineData(13, true)]
    [InlineData(8000, true)]
    [InlineData(91, false)]
    async Task should_back_off_only_after_a_denial(int code, bool denied)
    {
        var error = new MongoCommandException(
            new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017))),
            "Index creation failed",
            new BsonDocument("createIndexes", "test"),
            new BsonDocument { { "ok", 0 }, { "code", code } });
        SetUpIndexCreation(_ => Task.FromException<IEnumerable<string>>(error));

        (await Assert.ThrowsAsync<MongoCommandException>(() => Save())).ShouldEqual(error);
        await ShouldHaveCreatedIndexes(1);
        await ShouldHaveSaved(0);

        SetUpIndexCreation(_ => Task.FromResult<IEnumerable<string>>(["value"]));
        _indexes.ClearReceivedCalls();
        if (denied)
        {
            (await Assert.ThrowsAsync<MongoCommandException>(() => Save())).ShouldEqual(error);
            _indexes.ReceivedCalls().ShouldBeEmpty();
            await ShouldHaveSaved(0);
            _time.Advance(_backoff + TimeSpan.FromSeconds(1));
        }

        await Save();
        await Save();
        await ShouldHaveCreatedIndexes(1);
        await ShouldHaveSaved(2);
    }
}
