// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;
using MongoDB.Bson;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeExplain;

public class when_reading_plans
{
    [Theory]
    [InlineData(StorageProvider.PostgreSql, "postgres.json", "Limit + Index Scan", null, 5L, 2L, 5L)]
    [InlineData(StorageProvider.Mongo, "mongo.json", "FETCH + IXSCAN", 7L, 5L, 2L, null)]
    [InlineData(StorageProvider.Sqlite, "sqlite.txt", "SEARCH + USE TEMP B-TREE", null, null, null, null)]
    [InlineData(StorageProvider.SqlServer, "sqlserver.xml", "Index Seek", null, 5L, 2L, 9L)]
    void should_extract_the_winning_plan(StorageProvider provider, string fixture, string scan, long? keys, long? examined, long? returned, long? buffers)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "for_ShapeExplain", "fixtures", fixture));
        var plan = provider switch
        {
            StorageProvider.PostgreSql => PlanParsers.PostgreSql(text),
            StorageProvider.Mongo => PlanParsers.Mongo(BsonDocument.Parse(text)),
            StorageProvider.Sqlite => PlanParsers.Sqlite(text),
            _ => PlanParsers.SqlServer(text, "Table 'events'. Scan count 1, logical reads 9, physical reads 0.")
        };
        Assert.Equal(["ix_type"], plan.Indexes);
        Assert.Equal((scan, keys, examined, returned, buffers), (plan.Scan, plan.ExaminedKeys, plan.ExaminedRows, plan.ReturnedRows, plan.Buffers));
    }
}
