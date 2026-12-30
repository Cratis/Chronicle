// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Secrets;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Secrets;

/// <summary>
/// Represents an implementation of <see cref="ISecretStorage"/> for MongoDB.
/// </summary>
/// <param name="database">The MongoDB <see cref="IDatabase"/>.</param>
public class SecretStorage(IDatabase database) : ISecretStorage
{
    IMongoCollection<SecretDocument> Collection => database.GetCollection<SecretDocument>(WellKnownCollectionNames.Secrets);

    /// <inheritdoc/>
    public Task Save(SecretRecord secret)
    {
        var document = SecretDocument.From(secret);
        return DuplicateKeyConvergence.UpsertWithRetry(() => Collection.ReplaceOneAsync(
            _ => _.Id == document.Id,
            document,
            new ReplaceOptions { IsUpsert = true }));
    }

    /// <inheritdoc/>
    public async Task<bool> Remove(string eventStore, string @namespace, string name)
    {
        var id = SecretRecord.IdFor(eventStore, @namespace, name);
        var result = await Collection.DeleteOneAsync(_ => _.Id == id);
        return result.DeletedCount > 0;
    }

    /// <inheritdoc/>
    public async Task<SecretRecord?> Get(string eventStore, string @namespace, string name)
    {
        var id = SecretRecord.IdFor(eventStore, @namespace, name);
        var cursor = await Collection.FindAsync(_ => _.Id == id);
        return (await cursor.FirstOrDefaultAsync())?.ToRecord();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SecretRecord>> GetGlobal()
    {
        var cursor = await Collection.FindAsync(_ => _.EventStore == string.Empty);
        return (await cursor.ToListAsync()).Select(_ => _.ToRecord());
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SecretRecord>> GetForEventStore(string eventStore)
    {
        var cursor = await Collection.FindAsync(_ => _.EventStore == eventStore);
        return (await cursor.ToListAsync()).Select(_ => _.ToRecord());
    }
}
