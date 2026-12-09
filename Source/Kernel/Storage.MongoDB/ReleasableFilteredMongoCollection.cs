// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// A filtered collection that shares the originating database handle's lifetime.
/// </summary>
/// <typeparam name="TDocument">The document type.</typeparam>
/// <param name="database">The originating database handle.</param>
/// <param name="inner">The native filtered collection.</param>
internal sealed class ReleasableFilteredMongoCollection<TDocument>(ReleasableMongoDatabase database, IFilteredMongoCollection<TDocument> inner)
    : ReleasableMongoCollection<TDocument>(database, inner), IFilteredMongoCollection<TDocument>
{
    /// <inheritdoc/>
    public FilterDefinition<TDocument> Filter => inner.Filter;
}
