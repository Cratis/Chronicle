// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.Security;
using Cratis.Reactive;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using ApplicationId = Cratis.Chronicle.Concepts.Security.ApplicationId;

namespace Cratis.Chronicle.Storage.MongoDB.Security;

/// <summary>
/// MongoDB implementation of <see cref="IApplicationStorage"/>.
/// </summary>
/// <param name="database">MongoDB database.</param>
public class ApplicationStorage(IDatabase database) : IApplicationStorage
{
    const string CollectionName = WellKnownCollectionNames.Applications;
    readonly IMongoCollection<Application> _collection = database.GetCollection<Application>(CollectionName);

    /// <inheritdoc/>
    public ISubject<IEnumerable<Application>> ObserveAll() =>
        new TransformingSubject<IEnumerable<Application>, IEnumerable<Application>>(
            _collection.Observe(),
            users => users);

    /// <inheritdoc/>
    public async Task<Application?> GetById(ApplicationId id, CancellationToken cancellationToken = default)
    {
        var cursor = await _collection.FindAsync(_ => _.Id == id, cancellationToken: cancellationToken);
        return await cursor.FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Application?> GetByClientId(ClientId clientId, CancellationToken cancellationToken = default)
    {
        var cursor = await _collection.FindAsync(_ => _.ClientId == clientId, cancellationToken: cancellationToken);
        return await cursor.FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task Create(Application application, CancellationToken cancellationToken = default) =>
        _collection.InsertOnce(application, _ => _.Id == application.Id, winner => IsEquivalent(application, winner), cancellationToken);

    /// <inheritdoc/>
    public Task Update(Application application, CancellationToken cancellationToken = default) =>
        _collection.ReplaceOneAsync(_ => _.Id == application.Id, application, cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public Task Delete(ApplicationId id, CancellationToken cancellationToken = default) =>
        _collection.DeleteOneAsync(_ => _.Id == id, cancellationToken);

    /// <inheritdoc/>
    public async Task<IEnumerable<Application>> GetAll(CancellationToken cancellationToken = default)
    {
        var cursor = await _collection.FindAsync(_ => true, cancellationToken: cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<long> Count(CancellationToken cancellationToken = default) =>
        await _collection.CountDocumentsAsync(_ => true, cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public async Task<IEnumerable<Application>> List(int? count, int? offset, CancellationToken cancellationToken = default)
    {
        var findOptions = new FindOptions<Application>
        {
            Skip = offset,
            Limit = count
        };

        var cursor = await _collection.FindAsync(_ => true, findOptions, cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Application>> FindByRedirectUri(string redirectUri, CancellationToken cancellationToken = default)
    {
        var cursor = await _collection.FindAsync(_ => _.RedirectUris.Contains(redirectUri), cancellationToken: cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Application>> FindByPostLogoutRedirectUri(string postLogoutRedirectUri, CancellationToken cancellationToken = default)
    {
        var cursor = await _collection.FindAsync(_ => _.PostLogoutRedirectUris.Contains(postLogoutRedirectUri), cancellationToken: cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    bool IsEquivalent(Application application, Application winner)
    {
        var applicationFields = application with { Properties = [] };
        var winnerFields = winner with { Properties = [] };
        if (!applicationFields.IsEquivalentTo(winnerFields))
        {
            return false;
        }

        if (_collection.DocumentSerializer is not IBsonDocumentSerializer serializer ||
            !serializer.TryGetMemberSerializationInfo(nameof(Application.Properties), out var properties))
        {
            return false;
        }

        // Preserve stored BSON equality for Properties until the lossy MongoDB serialization is fixed separately.
        return properties.SerializeValue(application.Properties).Equals(properties.SerializeValue(winner.Properties));
    }
}
