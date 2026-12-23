// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Looks up which physical collections exist and the UUID that identifies each of them, which a rename keeps.
/// </summary>
static class CollectionIdentity
{
    const int Unauthorized = 13;

    /// <summary>
    /// Gets the state of a read model's collection and the collection a promotion claims, with a single listCollections command.
    /// </summary>
    /// <param name="database">The database holding the collections.</param>
    /// <param name="containerName">The name of the collection to describe.</param>
    /// <param name="promotingName">The name a replay is claimed under while it is promoted.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The <see cref="CollectionState"/>.</returns>
    internal static async Task<CollectionState> GetState(IMongoDatabase database, string containerName, string promotingName, CancellationToken cancellationToken = default)
    {
        var options = new ListCollectionsOptions { Filter = NameFilter(containerName, promotingName) };
        using var cursor = await database.ListCollectionsAsync(options, cancellationToken);
        var listed = await cursor.ToListAsync(cancellationToken);
        var primary = listed.FirstOrDefault(collection => collection["name"] == containerName);
        var promotingExists = listed.Exists(collection => collection["name"] == promotingName);
        var primaryId = primary is null ? null : IdOf(primary) ?? BsonNull.Value;
        return new CollectionState(promotingExists, primary is not null, primaryId);
    }

    /// <summary>
    /// Gets the state an exactly-once write needs, where an existing collection has to have a UUID.
    /// </summary>
    /// <remarks>
    /// MongoDB finds a collection directly only when the filter is an exact name; a regular expression makes it go through
    /// every collection in the database. The collection a promotion claims is therefore only looked for, together with the
    /// written one, when the written one is missing.
    /// </remarks>
    /// <param name="database">The database holding the collections.</param>
    /// <param name="containerName">The name of the collection that is written.</param>
    /// <param name="promotingName">The name a replay is claimed under while it is promoted.</param>
    /// <returns>The <see cref="CollectionState"/>.</returns>
    /// <exception cref="CollectionIdentityUnavailable">The UUID cannot be read.</exception>
    internal static async Task<CollectionState> GetStateForExactlyOnceWrite(IMongoDatabase database, string containerName, string promotingName)
    {
        CollectionState state;
        try
        {
            var written = await Find(database, containerName);
            state = written is null
                ? await GetState(database, containerName, promotingName)
                : new CollectionState(false, true, IdOf(written) ?? BsonNull.Value);
        }
        catch (MongoCommandException exception) when (exception.Code == Unauthorized)
        {
            throw CollectionIdentityUnavailable.NotAllowed(new ReadModelContainerName(containerName), database.DatabaseNamespace.DatabaseName, exception);
        }

        return state.PrimaryExists && state.PrimaryId is not BsonBinaryData
            ? throw CollectionIdentityUnavailable.NotReturned(new ReadModelContainerName(containerName), database.DatabaseNamespace.DatabaseName)
            : state;
    }

    /// <summary>
    /// Gets the UUID of a collection.
    /// </summary>
    /// <param name="database">The database holding the collection.</param>
    /// <param name="name">The name of the collection.</param>
    /// <returns>The UUID, or null when the collection does not exist or the server does not return one.</returns>
    internal static async Task<BsonValue?> Of(IMongoDatabase database, string name)
    {
        var collection = await Find(database, name);
        return collection is null ? null : IdOf(collection);
    }

    /// <summary>
    /// Gets the UUIDs of every collection in a database.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <returns>The UUIDs.</returns>
    internal static async Task<IReadOnlyList<BsonValue>> All(IMongoDatabase database)
    {
        var collections = await (await database.ListCollectionsAsync()).ToListAsync();
        return collections.Select(IdOf).OfType<BsonValue>().ToList();
    }

    static async Task<BsonDocument?> Find(IMongoDatabase database, string name)
    {
        var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
        using var cursor = await database.ListCollectionsAsync(options);
        return (await cursor.ToListAsync()).FirstOrDefault();
    }

    static BsonValue? IdOf(BsonDocument collection) =>
        collection.TryGetValue("info", out var info) && info.AsBsonDocument.TryGetValue("uuid", out var uuid) ? uuid : null;

    /// <summary>
    /// Builds the listCollections filter matching either name. Deliberately not an operator document such as
    /// $in: MongoDB Atlas shared and Flex tiers only accept a plain string or a regular expression for the
    /// name filter and fail any other shape with "can't get regex from filter doc not a regex".
    /// </summary>
    /// <param name="names">The collection names to match exactly.</param>
    /// <returns>The filter document.</returns>
    static BsonDocument NameFilter(params string[] names) =>
        new("name", new BsonRegularExpression($"^({string.Join('|', names.Select(Regex.Escape))})$"));
}
