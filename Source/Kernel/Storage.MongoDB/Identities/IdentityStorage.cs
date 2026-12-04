// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reactive.Subjects;
using System.Threading.Channels;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Reactive;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Identities;

/// <summary>
/// Represents an implementation of <see cref="IIdentityStorage"/> using MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="IdentityStorage"/> class.
/// </remarks>
/// <param name="database">The cluster database.</param>
/// <param name="logger">Logger for logging.</param>
public class IdentityStorage(
    IEventStoreNamespaceDatabase database,
    ILogger<IdentityStorage> logger) : IIdentityStorage
{
    /// <summary>
    /// The maximum number of identity ids in one database query.
    /// </summary>
    const int IdentityReadBatchSize = 500;

    static readonly TimeSpan _missRefreshInterval = TimeSpan.FromSeconds(5);

    readonly Lock _populationLock = new();
    readonly Channel<bool> _snapshotWrites = CreateSnapshotWriteGate();
    readonly TimeProvider _timeProvider = TimeProvider.System;
    volatile Snapshot _snapshot = new(ImmutableDictionary<IdentityId, Identity>.Empty, ImmutableDictionary<string, IdentityId>.Empty, ImmutableDictionary<string, IdentityId>.Empty, null);
    Task? _population;

    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityStorage"/> class with a clock for miss retries.
    /// </summary>
    /// <param name="database">The namespace database.</param>
    /// <param name="logger">Logger for logging.</param>
    /// <param name="timeProvider">The clock used to pace population on misses.</param>
    internal IdentityStorage(IEventStoreNamespaceDatabase database, ILogger<IdentityStorage> logger, TimeProvider timeProvider)
        : this(database, logger) => _timeProvider = timeProvider;

    /// <inheritdoc/>
    public Task Populate() => Populate(force: true);

    /// <inheritdoc/>
    public async Task<IImmutableList<IdentityId>> GetFor(Identity identity)
    {
        var chain = new List<IdentityId>();
        var current = identity;
        while (current is not null)
        {
            chain.Add(await GetSingleFor(current));
            current = current.OnBehalfOf;
        }

        return chain.ToImmutableList();
    }

    /// <inheritdoc/>
    public async Task<Identity> GetFor(IEnumerable<IdentityId> chain)
    {
        var chainArray = chain.ToArray();
        var current = Identity.NotSet;
        Identity? previous = null;
        for (var chainIndex = chainArray.Length - 1; chainIndex >= 0; chainIndex--)
        {
            var identityId = chainArray[chainIndex];
            current = await GetSingleFor(identityId) with { OnBehalfOf = previous };
            previous = current;
        }

        return current;
    }

    /// <inheritdoc/>
    public async Task<Identity> GetSingleFor(IdentityId identityId)
    {
        if (identityId == IdentityId.NotSet) return Identity.NotSet;

        return await FindCached(identityId) ?? Identity.Unknown;
    }

    /// <inheritdoc/>
    public async Task<IdentityId> GetSingleFor(Identity identity)
    {
        var userName = identity.UserName.ToLowerInvariant();
        if (string.IsNullOrEmpty(userName))
        {
            logger.IdentityHasNoUserName(identity.Subject);
            userName = Username.Unknown;
        }

        if (TryGetSingleFor(_snapshot, identity, out var identityId)) return identityId;

        // Before creating, check the store for registrations by other silos even if ID misses are throttled.
        await Populate().ConfigureAwait(false);
        await _snapshotWrites.Reader.ReadAsync().ConfigureAwait(false);
        try
        {
            var snapshot = _snapshot;
            if (TryGetSingleFor(snapshot, identity, out identityId)) return identityId;

            identityId = IdentityId.New();
            await GetCollection().InsertOneAsync(new MongoDBIdentity
            {
                Id = identityId,
                Name = identity.Name,
                Subject = identity.Subject,
                UserName = userName
            }).ConfigureAwait(false);

            _snapshot = snapshot with
            {
                ById = snapshot.ById.Add(identityId, identity),
                BySubject = string.IsNullOrEmpty(identity.Subject) ? snapshot.BySubject : snapshot.BySubject.SetItem(identity.Subject, identityId),
                ByUserName = snapshot.ByUserName.SetItem(userName, identityId)
            };
            return identityId;
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> HasFor(IdentityId identityId) => await FindCached(identityId) is not null;

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<IdentityId, Identity>> GetByIds(IEnumerable<IdentityId> identityIds)
    {
        var ids = identityIds.Select(_ => _.Value).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<IdentityId, Identity>();
        }
        var result = new Dictionary<IdentityId, Identity>();
        foreach (var batch in ids.Chunk(IdentityReadBatchSize))
        {
            var filter = Builders<MongoDBIdentity>.Filter.In(_ => _.Id, batch);
            var identities = await GetCollection().Find(filter).ToListAsync().ConfigureAwait(false);
            foreach (var identity in identities)
            {
                result[identity.Id] = new Identity(identity.Subject, identity.Name, identity.UserName);
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public async Task Rename(string subject, string name)
    {
        await _snapshotWrites.Reader.ReadAsync().ConfigureAwait(false);
        try
        {
            var update = Builders<MongoDBIdentity>.Update.Set(_ => _.Name, name);
            await GetCollection().UpdateOneAsync(_ => _.Subject == subject, update).ConfigureAwait(false);

            var snapshot = _snapshot;
            if (snapshot.BySubject.TryGetValue(subject, out var identityId) && snapshot.ById.TryGetValue(identityId, out var existing))
            {
                _snapshot = snapshot with { ById = snapshot.ById.SetItem(identityId, existing with { Name = name }) };
            }
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Identity>> GetAll()
    {
        using var result = await GetCollection().FindAsync(_ => true);
        var all = await result.ToListAsync();
        return all.Select(_ => new Identity(_.Subject, _.Name, _.UserName));
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<Identity>> ObserveAll() =>
        new TransformingSubject<IEnumerable<MongoDBIdentity>, IEnumerable<Identity>>(
            GetCollection().Observe(),
            _ => _.Select(_ => new Identity(_.Subject, _.Name, _.UserName)));

    static Channel<bool> CreateSnapshotWriteGate()
    {
        // A single permit serializes writes without adding a disposable resource to the namespace cache.
        var gate = Channel.CreateBounded<bool>(1);
        gate.Writer.TryWrite(true);
        return gate;
    }

    async Task<Identity?> FindCached(IdentityId identityId)
    {
        if (_snapshot.ById.TryGetValue(identityId, out var identity)) return identity;

        await Populate(force: false).ConfigureAwait(false);
        return _snapshot.ById.GetValueOrDefault(identityId);
    }

    Task Populate(bool force)
    {
        lock (_populationLock)
        {
            if (_population is { IsCompleted: false } pending) return pending;
            if (!force && _snapshot.IsFresh(_timeProvider)) return Task.CompletedTask;

            return _population = PopulateSnapshot();
        }
    }

    async Task PopulateSnapshot()
    {
        // Serialize the database read with local writes so a refresh cannot overwrite a newly published entry.
        await _snapshotWrites.Reader.ReadAsync().ConfigureAwait(false);
        try
        {
            logger.Populating();

            using var result = await GetCollection().WithReadPreference(ReadPreference.Primary).FindAsync(_ => true).ConfigureAwait(false);
            var allIdentities = await result.ToListAsync().ConfigureAwait(false);
            var byId = allIdentities.ToImmutableDictionary(_ => (IdentityId)_.Id, _ => new Identity(_.Subject, _.Name, _.UserName));
            var bySubject = allIdentities.Where(_ => !string.IsNullOrEmpty(_.Subject))
                                         .GroupBy(_ => _.Subject)
                                         .ToImmutableDictionary(_ => _.Key, _ => (IdentityId)_.Last().Id);
            var byUserName = allIdentities.GroupBy(_ => _.UserName.ToLowerInvariant())
                                          .ToImmutableDictionary(_ => _.Key, _ => (IdentityId)_.Last().Id);
            foreach (var (userName, identityId) in byUserName)
            {
                logger.IdentityRegisteredByUserName(userName, identityId);
            }

            _snapshot = new(byId, bySubject, byUserName, _timeProvider.GetTimestamp());
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    bool TryGetSingleFor(Snapshot snapshot, Identity identity, out IdentityId identityId)
    {
        var userName = identity.UserName.ToLowerInvariant();
        logger.TryingToGetSingleFor(identity.UserName, identity.Subject);

        if (!string.IsNullOrEmpty(identity.Subject) && snapshot.BySubject.TryGetValue(identity.Subject, out var identityIdBySubject))
        {
            identityId = identityIdBySubject;
            logger.UserFoundBySubject(identity.Subject, identityId);
            return true;
        }

        if (!string.IsNullOrEmpty(identity.UserName) && snapshot.ByUserName.TryGetValue(userName, out var identityIdByUserName))
        {
            identityId = identityIdByUserName;
            logger.UserFoundByName(identity.UserName, identityId);
            return true;
        }
        identityId = Guid.Empty;
        logger.UserNotFound(identity.UserName, identity.Subject);

        return false;
    }

    IMongoCollection<MongoDBIdentity> GetCollection() => database.GetCollection<MongoDBIdentity>(WellKnownCollectionNames.Identities);

    sealed record Snapshot(
        ImmutableDictionary<IdentityId, Identity> ById,
        ImmutableDictionary<string, IdentityId> BySubject,
        ImmutableDictionary<string, IdentityId> ByUserName,
        long? PopulatedAt)
    {
        public bool IsFresh(TimeProvider timeProvider) =>
            PopulatedAt is long populatedAt && timeProvider.GetElapsedTime(populatedAt) < _missRefreshInterval;
    }
}
