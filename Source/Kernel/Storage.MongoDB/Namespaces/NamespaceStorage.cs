// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces;

/// <summary>
/// Represents an implementation of <see cref="INamespaceStorage"/>.
/// </summary>
/// <param name="database"><see cref="IDatabase"/> for storage.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="lifecycles">The optional namespace lifecycles; namespaces they no longer admit are left out of the listing.</param>
public class NamespaceStorage(
    IEventStoreDatabase database,
    ILogger<NamespaceStorage> logger,
    INamespaceLifecycleStorage? lifecycles = null) : INamespaceStorage
{
    /// <inheritdoc/>
    public async Task Ensure(EventStoreNamespaceName name)
    {
        using var result = await GetCollection().FindAsync(Builders<MongoDBNamespace>.Filter.Eq(_ => _.Name, (string)name));
        if (!await result.AnyAsync())
        {
            await Create(name, DateTimeOffset.UtcNow);
        }
    }

    /// <inheritdoc/>
    public Task Create(EventStoreNamespaceName name, DateTimeOffset created)
    {
        logger.Creating(name);

        var @namespace = new MongoDBNamespace
        {
            Name = name,
            Created = created
        };

        return GetCollection().ReplaceOneAsync(
            Builders<MongoDBNamespace>.Filter.Eq(_ => _.Name, (string)name),
            @namespace,
            new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public async Task Delete(EventStoreNamespaceName name)
    {
        logger.Deleting(name);

        await GetCollection().DeleteOneAsync(Builders<MongoDBNamespace>.Filter.Eq(_ => _.Name, (string)name));
    }

    /// <inheritdoc/>
    public Task<bool> IsListed(EventStoreNamespaceName name) => GetCollection()
        .Find(Builders<MongoDBNamespace>.Filter.Eq(_ => _.Name, name.Value), new FindOptions { Collation = Collation.Simple })
        .AnyAsync();

    /// <inheritdoc/>
    public async Task<IEnumerable<NamespaceState>> GetAll()
    {
        using var result = await GetCollection().FindAsync(_ => true);
        var namespaces = await result.ToListAsync();
        return await Admitted(namespaces);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<NamespaceState>> GetAllWithoutProvisioning()
    {
        var rows = await GetCollection().Find(_ => true).ToListAsync();
        return rows.Select(row => new NamespaceState(row.Name, row.Created)).ToArray();
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<NamespaceState>> ObserveAll() =>
        Subject.Create<IEnumerable<NamespaceState>>(
            System.Reactive.Observer.Create<IEnumerable<NamespaceState>>(_ => { }),
            Observable.Defer(() => ObserveListing().Select(_ => Observable.FromAsync(() => Admitted(_))).Concat()));

    IObservable<IEnumerable<MongoDBNamespace>> ObserveListing()
    {
        var collection = GetCollection();
        var listing = collection.Observe();
        if (lifecycles is null) return listing;

        // Both observations share the database watch. Lifecycle revisions only trigger a fresh admission read;
        // they do not affect the listing's paging, sorting or total count.
        var revisions = collection.Database.GetCollection<NamespaceLifecycleRevision>(WellKnownCollectionNames.NamespaceLifecycles)
            .Observe(filter: _ => true, ignoreQueryContext: true);
        return listing.CombineLatest(revisions, (namespaces, _) => namespaces);
    }

    async Task<IEnumerable<NamespaceState>> Admitted(IEnumerable<MongoDBNamespace> namespaces)
    {
        var listed = namespaces.Select(_ => new NamespaceState(_.Name, _.Created)).ToArray();
        return lifecycles is null ? listed : await NamespaceAdmission.Admitted(listed, lifecycles);
    }

    IMongoCollection<MongoDBNamespace> GetCollection() => database.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces);
}
