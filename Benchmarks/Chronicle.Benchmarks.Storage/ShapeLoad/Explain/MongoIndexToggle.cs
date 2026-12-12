// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Hides an existing index or creates a temporary MongoDB index.</summary>
/// <param name="collection">The benchmark collection.</param>
/// <param name="variant">The requested counterfactual.</param>
/// <param name="index">The index to change.</param>
internal sealed class MongoIndexToggle(IMongoCollection<BsonDocument> collection, IndexVariant variant, CandidateIndex index) : IIndexToggle
{
    bool _restore;

    /// <inheritdoc/>
    public async Task Apply()
    {
        _restore = true;
        if (variant == IndexVariant.Remove)
        {
            await Hide(true, RunBudget.Current.Token);
        }
        else
        {
            await collection.Indexes.CreateOneAsync(
                new CreateIndexModel<BsonDocument>(new BsonDocument(index.Columns.Select(column => new BsonElement(column, 1))), new() { Name = index.Name }),
                cancellationToken: RunBudget.Current.Token);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (!_restore) return;
        _restore = false;
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            if (variant == IndexVariant.Remove) await Hide(false, cleanup.Token);
            else await collection.Indexes.DropOneAsync(index.Name, cleanup.Token);
        }
        catch (MongoCommandException error) when (variant == IndexVariant.Create && error.CodeName == "IndexNotFound")
        {
            // The create did not take effect.
        }
        catch (Exception error)
        {
            throw new IndexRestoreFailed("MongoDB index restore failed.", error);
        }
    }

    Task<BsonDocument> Hide(bool hidden, CancellationToken token)
    {
        var command = new BsonDocument
        {
            ["collMod"] = collection.CollectionNamespace.CollectionName,
            ["index"] = new BsonDocument { ["name"] = index.Name, ["hidden"] = hidden }
        };
        return collection.Database.RunCommandAsync<BsonDocument>(command, cancellationToken: token);
    }
}
