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
    public async Task<FederationPendingKeyState?> Get() => (await _collection.Find(_filter).FirstOrDefaultAsync())?.State;

    /// <inheritdoc/>
    public Task Save(FederationPendingKeyState state) =>
        _collection.ReplaceOneAsync(_filter, new FederationPendingKeyDocument(Slot, state), new ReplaceOptions { IsUpsert = true });

    /// <inheritdoc/>
    public Task Delete() => _collection.DeleteOneAsync(_filter);
}
