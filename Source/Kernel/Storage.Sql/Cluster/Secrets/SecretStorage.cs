// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Secrets;

/// <summary>
/// Represents an implementation of <see cref="ISecretStorage"/> for SQL.
/// </summary>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class SecretStorage(IDatabase database) : ISecretStorage
{
    /// <inheritdoc/>
    public async Task Save(SecretRecord secret)
    {
        await using var scope = await database.Cluster();
        await scope.DbContext.Secrets.Upsert(new SecretEntity
        {
            Id = secret.Id,
            EventStore = secret.EventStore,
            Namespace = secret.Namespace,
            Name = secret.Name,
            ProtectedValue = secret.ProtectedValue,
            Modified = secret.Modified
        });
    }

    /// <inheritdoc/>
    public async Task<bool> Remove(string eventStore, string @namespace, string name)
    {
        var id = SecretRecord.IdFor(eventStore, @namespace, name);
        await using var scope = await database.Cluster();
        return await scope.DbContext.Secrets.Where(_ => _.Id == id).ExecuteDeleteAsync() > 0;
    }

    /// <inheritdoc/>
    public async Task<SecretRecord?> Get(string eventStore, string @namespace, string name)
    {
        var id = SecretRecord.IdFor(eventStore, @namespace, name);
        await using var scope = await database.Cluster();
        var entity = await scope.DbContext.Secrets.AsNoTracking().FirstOrDefaultAsync(_ => _.Id == id);
        return entity is null ? null : ToRecord(entity);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SecretRecord>> GetGlobal()
    {
        await using var scope = await database.Cluster();
        var entities = await scope.DbContext.Secrets.AsNoTracking().Where(_ => _.EventStore == string.Empty).ToListAsync();
        return entities.Select(ToRecord).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SecretRecord>> GetForEventStore(string eventStore)
    {
        await using var scope = await database.Cluster();
        var entities = await scope.DbContext.Secrets.AsNoTracking().Where(_ => _.EventStore == eventStore).ToListAsync();
        return entities.Select(ToRecord).ToArray();
    }

    static SecretRecord ToRecord(SecretEntity entity) => new(entity.EventStore, entity.Namespace, entity.Name, entity.ProtectedValue, entity.Modified);
}
