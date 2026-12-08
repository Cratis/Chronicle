// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reactive.Subjects;
using System.Threading.Channels;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities;

/// <summary>
/// Represents an implementation of <see cref="IIdentityStorage"/> using SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="namespace">The name of the namespace.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class IdentityStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, IDatabase database) : IIdentityStorage
{
    /// <summary>
    /// The maximum number of identity ids in one database query.
    /// </summary>
    const int IdentityReadBatchSize = 500;

    readonly Channel<bool> _snapshotWrites = CreateSnapshotWriteGate();
    volatile Snapshot _snapshot = new(
        ImmutableDictionary<IdentityId, Concepts.Identities.Identity>.Empty,
        ImmutableDictionary<string, IdentityId>.Empty,
        ImmutableDictionary<string, IdentityId>.Empty);

    /// <inheritdoc/>
    /// <remarks>
    /// All rows are retained by ID. For duplicate subjects or case-insensitive usernames,
    /// the corresponding lookup index uses the first row in ascending Guid value order.
    /// </remarks>
    public async Task Populate()
    {
        await _snapshotWrites.Reader.ReadAsync();
        try
        {
            await PopulateSnapshot();
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    /// <inheritdoc/>
    public async Task<IImmutableList<IdentityId>> GetFor(Concepts.Identities.Identity identity)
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
    public async Task<Concepts.Identities.Identity> GetFor(IEnumerable<IdentityId> chain)
    {
        var reversedChain = chain.Reverse().ToArray();
        Concepts.Identities.Identity? onBehalfOf = null;

        foreach (var identityId in reversedChain.Skip(1))
        {
            var identity = await GetSingleFor(identityId);
            onBehalfOf = new Concepts.Identities.Identity(identity.Subject, identity.Name, identity.UserName, onBehalfOf);
        }

        var topLevelIdentity = await GetSingleFor(reversedChain[0]);
        return new Concepts.Identities.Identity(topLevelIdentity.Subject, topLevelIdentity.Name, topLevelIdentity.UserName, onBehalfOf);
    }

    /// <inheritdoc/>
    public async Task<Concepts.Identities.Identity> GetSingleFor(IdentityId identityId) =>
        await FindCached(identityId) ?? Concepts.Identities.Identity.Unknown;

    /// <inheritdoc/>
    public async Task<IdentityId> GetSingleFor(Concepts.Identities.Identity identity)
    {
        if (TryGetSingleFor(_snapshot, identity, out var identityId)) return identityId;

        await _snapshotWrites.Reader.ReadAsync();
        try
        {
            if (TryGetSingleFor(_snapshot, identity, out identityId)) return identityId;

            // Refresh before inserting so registrations by other silos can be found.
            await PopulateSnapshot();
            var snapshot = _snapshot;
            if (TryGetSingleFor(snapshot, identity, out identityId)) return identityId;

            identityId = IdentityId.New();
            await using var scope = await database.Namespace(eventStore, @namespace);
            scope.DbContext.Identities.Add(identity.ToEntity(identityId));
            await scope.DbContext.SaveChangesAsync();

            _snapshot = snapshot with
            {
                ById = snapshot.ById.Add(identityId, identity),
                BySubject = string.IsNullOrEmpty(identity.Subject) ? snapshot.BySubject : snapshot.BySubject.Add(identity.Subject, identityId),
                ByUserName = string.IsNullOrEmpty(identity.UserName) ? snapshot.ByUserName : snapshot.ByUserName.Add(identity.UserName.ToLowerInvariant(), identityId)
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
    public async Task<IReadOnlyDictionary<IdentityId, Concepts.Identities.Identity>> GetByIds(IEnumerable<IdentityId> identityIds)
    {
        var ids = identityIds.Select(_ => _.Value).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<IdentityId, Concepts.Identities.Identity>();
        }
        await using var scope = await database.Namespace(eventStore, @namespace);
        var result = new Dictionary<IdentityId, Concepts.Identities.Identity>();

        // Chains can contain more ids than locators; keep SQL parameter counts bounded as well.
        foreach (var batch in ids.Chunk(IdentityReadBatchSize))
        {
            var identities = await scope.DbContext.Identities.AsNoTracking().Where(_ => batch.Contains(_.Id)).ToListAsync();
            foreach (var identity in identities)
            {
                result[identity.Id] = identity.ToIdentity();
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public async Task Rename(string subject, string name)
    {
        await _snapshotWrites.Reader.ReadAsync();
        try
        {
            await using var scope = await database.Namespace(eventStore, @namespace);
            var matches = await scope.DbContext.Identities.WhereExact(scope.DbContext, _ => _.Subject, subject).ToListAsync();

            // Use the same Guid ordering as the subject index, irrespective of the SQL provider.
            var entity = matches.MinBy(_ => _.Id);
            if (entity is null) return;

            entity.Name = name;
            await scope.DbContext.SaveChangesAsync();

            var snapshot = _snapshot;
            if (snapshot.ById.TryGetValue(entity.Id, out var existing))
            {
                _snapshot = snapshot with { ById = snapshot.ById.SetItem(entity.Id, existing with { Name = name }) };
            }
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Identities.Identity>> GetAll()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var identities = await scope.DbContext.Identities.ToListAsync();
        return identities.Select(_ => _.ToIdentity());
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<Concepts.Identities.Identity>> ObserveAll()
    {
        // For SQL implementation, we'll create a simple subject that provides current data
        // This could be enhanced with actual database change tracking in the future
        var subject = new BehaviorSubject<IEnumerable<Concepts.Identities.Identity>>([]);

        Task.Run(async () =>
        {
            var identities = await GetAll();
            subject.OnNext(identities);
        });

        return subject;
    }

    static Channel<bool> CreateSnapshotWriteGate()
    {
        // A single permit serializes database and snapshot writes without a disposable gate.
        var gate = Channel.CreateBounded<bool>(1);
        gate.Writer.TryWrite(true);
        return gate;
    }

    static bool TryGetSingleFor(Snapshot snapshot, Concepts.Identities.Identity identity, out IdentityId identityId)
    {
        if (!string.IsNullOrEmpty(identity.Subject) && snapshot.BySubject.TryGetValue(identity.Subject, out var identityIdBySubject))
        {
            identityId = identityIdBySubject;
            return true;
        }

        if (!string.IsNullOrEmpty(identity.UserName) && snapshot.ByUserName.TryGetValue(identity.UserName.ToLowerInvariant(), out var identityIdByUserName))
        {
            identityId = identityIdByUserName;
            return true;
        }

        identityId = IdentityId.NotSet;
        return false;
    }

    async Task<Concepts.Identities.Identity?> FindCached(IdentityId identityId)
    {
        if (_snapshot.ById.TryGetValue(identityId, out var identity)) return identity;

        await _snapshotWrites.Reader.ReadAsync();
        try
        {
            if (_snapshot.ById.TryGetValue(identityId, out identity)) return identity;

            await PopulateSnapshot();
            return _snapshot.ById.GetValueOrDefault(identityId);
        }
        finally
        {
            _snapshotWrites.Writer.TryWrite(true);
        }
    }

    async Task PopulateSnapshot()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var allIdentities = await scope.DbContext.Identities.ToListAsync();
        var ordered = allIdentities.OrderBy(_ => _.Id).ToArray();
        var byId = allIdentities.ToImmutableDictionary(_ => (IdentityId)_.Id, _ => _.ToIdentity());
        var bySubject = ordered.Where(_ => !string.IsNullOrEmpty(_.Subject))
                               .GroupBy(_ => _.Subject)
                               .ToImmutableDictionary(_ => _.Key, _ => (IdentityId)_.First().Id);
        var byUserName = ordered.Where(_ => !string.IsNullOrEmpty(_.UserName))
                                .GroupBy(_ => _.UserName.ToLowerInvariant())
                                .ToImmutableDictionary(_ => _.Key, _ => (IdentityId)_.First().Id);
        _snapshot = new(byId, bySubject, byUserName);
    }

    sealed record Snapshot(
        ImmutableDictionary<IdentityId, Concepts.Identities.Identity> ById,
        ImmutableDictionary<string, IdentityId> BySubject,
        ImmutableDictionary<string, IdentityId> ByUserName);
}
