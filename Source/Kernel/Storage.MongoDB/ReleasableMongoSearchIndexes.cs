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
        release.Run(inner, (models, cancellationToken), static (i, s) => i.CreateMany(s.models, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateSearchIndexModel> models, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (models, cancellationToken), static (i, s) => i.CreateManyAsync(s.models, s.cancellationToken));

    /// <inheritdoc/>
    public string CreateOne(BsonDocument definition, string? name = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (definition, name, cancellationToken), static (i, s) => i.CreateOne(s.definition, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public string CreateOne(CreateSearchIndexModel model, CancellationToken cancellationToken = default) =>
        release.Run(inner, (model, cancellationToken), static (i, s) => i.CreateOne(s.model, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(BsonDocument definition, string? name = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (definition, name, cancellationToken), static (i, s) => i.CreateOneAsync(s.definition, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(CreateSearchIndexModel model, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (model, cancellationToken), static (i, s) => i.CreateOneAsync(s.model, s.cancellationToken));

    /// <inheritdoc/>
    public void DropOne(string name, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (name, cancellationToken), static (i, s) => i.DropOne(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropOneAsync(string name, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (name, cancellationToken), static (i, s) => i.DropOneAsync(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(string? name = null, AggregateOptions? aggregateOptions = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (name, aggregateOptions, cancellationToken), static (i, s) => i.List(s.name, s.aggregateOptions, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(string? name = null, AggregateOptions? aggregateOptions = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (name, aggregateOptions, cancellationToken), static (i, s) => i.ListAsync(s.name, s.aggregateOptions, s.cancellationToken));

    /// <inheritdoc/>
    public void Update(string name, BsonDocument definition, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (name, definition, cancellationToken), static (i, s) => i.Update(s.name, s.definition, s.cancellationToken));

    /// <inheritdoc/>
    public Task UpdateAsync(string name, BsonDocument definition, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (name, definition, cancellationToken), static (i, s) => i.UpdateAsync(s.name, s.definition, s.cancellationToken));
}
