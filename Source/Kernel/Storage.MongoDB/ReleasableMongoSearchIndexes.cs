// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Search;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// MongoDB search index operations bound to the originating database handle's lifetime.
/// </summary>
/// <param name="inner">The native search index manager.</param>
/// <param name="release">The originating database handle's release state.</param>
internal sealed class ReleasableMongoSearchIndexes(IMongoSearchIndexManager inner, MongoDatabaseRelease release) : IMongoSearchIndexManager
{
    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IEnumerable<CreateSearchIndexModel> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateMany(models, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateSearchIndexModel> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateManyAsync(models, cancellationToken);

    /// <inheritdoc/>
    public string CreateOne(BsonDocument definition, string? name = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(definition, name, cancellationToken);

    /// <inheritdoc/>
    public string CreateOne(CreateSearchIndexModel model, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(model, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(BsonDocument definition, string? name = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(definition, name, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(CreateSearchIndexModel model, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(model, cancellationToken);

    /// <inheritdoc/>
    public void DropOne(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOne(name, cancellationToken);

    /// <inheritdoc/>
    public Task DropOneAsync(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOneAsync(name, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(string? name = null, AggregateOptions? aggregateOptions = null, CancellationToken cancellationToken = default) =>
        Guarded().List(name, aggregateOptions, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(string? name = null, AggregateOptions? aggregateOptions = null, CancellationToken cancellationToken = default) =>
        Guarded().ListAsync(name, aggregateOptions, cancellationToken);

    /// <inheritdoc/>
    public void Update(string name, BsonDocument definition, CancellationToken cancellationToken = default) =>
        Guarded().Update(name, definition, cancellationToken);

    /// <inheritdoc/>
    public Task UpdateAsync(string name, BsonDocument definition, CancellationToken cancellationToken = default) =>
        Guarded().UpdateAsync(name, definition, cancellationToken);

    IMongoSearchIndexManager Guarded()
    {
        release.ThrowIfReleased();
        return inner;
    }
}
