// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;

public abstract class a_real_collection_with_a_composite_child_to_find(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    protected const string RootId = "root-5";

    protected LookupMeasurement _sameOrder;
    protected LookupMeasurement _reordered;
    protected LookupMeasurement _scoped;

    async Task Establish()
    {
        // The unscoped lookup returns the first hit. Put it last in natural order to measure the full scan.
        var root = await _collection.FindOneAndDeleteAsync(new BsonDocument("_id", RootId));
        await _collection.InsertOneAsync(root);
    }

    protected async Task MeasureCompositeLookups()
    {
        var key = new ExpandoObject();
        var parts = (IDictionary<string, object?>)key;
        parts["a"] = "x-5";
        parts["b"] = "y-5";
        _sameOrder = await Measure("composite same order", await _sink.TryFindRootKeyByChildValue(ChildPath, key));
        var reversedKey = new ExpandoObject();
        var reversedParts = (IDictionary<string, object?>)reversedKey;
        reversedParts["b"] = "y-5";
        reversedParts["a"] = "x-5";
        _reordered = await Measure("composite reordered", await _sink.TryFindRootKeyByChildValue(ChildPath, reversedKey));
        var rootKey = new Key(RootId, ArrayIndexers.NoIndexers);
        _scoped = await Measure("composite scoped", await _sink.TryFindRootKeyByChildValueInRoot(ChildPath, key, rootKey));
    }

    protected void WriteCompositeMeasurements()
    {
        var output = TestContext.Current.TestOutputHelper;
        output?.WriteLine($"{_sameOrder}\n{_reordered}\n{_scoped}");
    }
}
