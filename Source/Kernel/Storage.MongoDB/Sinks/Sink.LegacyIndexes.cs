// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

public partial class Sink
{
    async Task DropLegacyIndex(IMongoCollection<BsonDocument> collection, List<BsonDocument> existingIndexes, IndexDefinition declared)
    {
        if (!ReadModelIndexKeys.IsTranslated(declared))
        {
            return;
        }

        var legacyName = ReadModelIndexKeys.LegacyName(declared);
        var legacyKey = ReadModelIndexKeys.For(declared);
        if (!existingIndexes.Exists(index =>
            index.GetValue("name", BsonNull.Value) == legacyName && HasMatchingKeyAndOptions(index, legacyKey)))
        {
            return;
        }

        var collectionName = collection.CollectionNamespace.CollectionName;
        try
        {
            await collection.Indexes.DropOneAsync(legacyName);
            logger.LegacyIndexDropped(collectionName, legacyName);
        }
        catch (MongoCommandException exception) when (exception.CodeName == "IndexNotFound")
        {
            // Another silo already removed this legacy index.
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LegacyIndexNotDropped(collectionName, legacyName, exception);
        }
    }
}
