// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// The indexes of a container that holds times of day as text.
/// </content>
public partial class Sink
{
    static Task<string> EnsureTextTimeContainerIndex(IMongoCollection<BsonDocument> collection) =>
        collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
            TextTimeContainer.IndexKeys,
            new CreateIndexOptions { Name = TextTimeContainer.IndexName }));

    async Task EnsureTextTimeIndex(IMongoCollection<BsonDocument> collection, List<BsonDocument> existingIndexes, BsonDocument keys, string managedName, Lazy<Task<BsonValue>> collation)
    {
        // A join can only hint a reserved name, so an equivalent index under an ordinary name does not stand in for one. The
        // server refuses a second index on the same key, so the ordinary one is left and reported.
        if (await IsIndexPresent(existingIndexes.FindAll(TextTimeContainer.IsDeclaredIndex), keys, collation))
        {
            return;
        }

        foreach (var index in existingIndexes.Where(index => !TextTimeContainer.IsDeclaredIndex(index) && index.GetValue("key", BsonNull.Value).Equals(keys)))
        {
            if (GetCollation(index).Equals(await collation.Value))
            {
                logger.OrdinaryIndexLeftInTextTimeContainer(collection.CollectionNamespace.CollectionName, index["name"].AsString, readModel.Identifier);
                return;
            }
        }

        await CreateIndex(collection, keys, TextTimeContainer.DeclaredIndexName(managedName), collation);
    }
}
