// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Security;

/// <summary>
/// Represents MongoDB storage for the cluster's pending federation key.
/// </summary>
/// <param name="database">The MongoDB database.</param>
public sealed class FederationPendingKeyStorage(IDatabase database) : IFederationPendingKeyStorage
{
    const string Slot = "pending-identity";
    static readonly FilterDefinition<FederationPendingKeyDocument> _filter = Builders<FederationPendingKeyDocument>.Filter.Eq(document => document.Id, Slot);
    readonly IMongoCollection<FederationPendingKeyDocument> _collection = database.GetCollection<FederationPendingKeyDocument>(WellKnownCollectionNames.FederationPendingKeys);

    /// <inheritdoc/>
    public async Task<FederationPendingKeyState?> Get()
    {
        try
        {
            return (await _collection.Find(_filter).FirstOrDefaultAsync())?.State;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException("Could not load the pending federation key.");
        }
    }

    /// <inheritdoc/>
    public async Task Save(FederationPendingKeyState state)
    {
        try
        {
            await _collection.ReplaceOneAsync(_filter, new FederationPendingKeyDocument(Slot, state), new ReplaceOptions { IsUpsert = true });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A rejected document can appear in driver errors. Do not log or attach the exception.
            throw new InvalidOperationException("Could not save the pending federation key.");
        }
    }

    /// <inheritdoc/>
    public Task Delete() => _collection.DeleteOneAsync(_filter);
}
