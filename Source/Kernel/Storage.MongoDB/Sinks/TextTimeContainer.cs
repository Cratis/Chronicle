// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Describes a read model container that holds times of day as text.
/// </summary>
/// <remarks>
/// Such a container has a validator that rejects every write, so only a writer that bypasses it can write, and a reserved
/// index that writer hints, so a write cannot recreate the container implicitly.
/// </remarks>
internal static class TextTimeContainer
{
    /// <summary>
    /// The name of the reserved index every text time container has.
    /// </summary>
    internal const string IndexName = "cratis_times_of_day_as_text";

    const string ReservedField = "__cratis_times_of_day";
    const int NamespaceExists = 48;

    /// <summary>
    /// Gets the validator that rejects every write not bypassing it.
    /// </summary>
    /// <remarks>The two conditions exclude each other, so not even a document that has the reserved field satisfies it.</remarks>
    internal static BsonDocument Validator => new("$and", new BsonArray
    {
        new BsonDocument(ReservedField, "text"),
        new BsonDocument(ReservedField, new BsonDocument("$exists", false))
    });

    /// <summary>
    /// Gets the keys of the reserved index every text time container has.
    /// </summary>
    internal static BsonDocument IndexKeys => new() { { "_id", 1 }, { ReservedField, 1 } };

    /// <summary>
    /// Creates the container with its validator and reserved index in one transaction.
    /// </summary>
    /// <param name="database">The database to create it in.</param>
    /// <param name="containerName">The name of the container.</param>
    /// <param name="validator">The validator to create it with, or null for <see cref="Validator"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Returns without error if the container already exists; the caller has to read its format again.</remarks>
    internal static async Task Create(IMongoDatabase database, string containerName, BsonDocument? validator = null, CancellationToken cancellationToken = default)
    {
        using var session = await database.Client.StartSessionAsync(cancellationToken: cancellationToken);
        try
        {
            await session.WithTransactionAsync(async (transaction, token) =>
            {
                await database.CreateCollectionAsync(transaction, containerName, new CreateCollectionOptions<BsonDocument> { Validator = validator ?? Validator }, token);
                await database.GetCollection<BsonDocument>(containerName).Indexes.CreateOneAsync(
                    transaction,
                    new CreateIndexModel<BsonDocument>(IndexKeys, new CreateIndexOptions { Name = IndexName }),
                    cancellationToken: token);
                return true;
            }, cancellationToken: cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == NamespaceExists)
        {
            // Another server created it first, possibly in the other format.
        }
    }

    /// <summary>
    /// Gets the format a container holds times of day in.
    /// </summary>
    /// <param name="listed">The container as listed by the server, or null if it does not exist.</param>
    /// <returns><see cref="TimeOfDayFormat.Text"/> if it has the validator; otherwise <see cref="TimeOfDayFormat.Date"/>.</returns>
    internal static TimeOfDayFormat FormatOf(BsonDocument? listed) =>
        listed is not null &&
        listed.TryGetValue("options", out var options) &&
        options.AsBsonDocument.TryGetValue("validator", out var validator) &&
        validator == Validator
            ? TimeOfDayFormat.Text
            : TimeOfDayFormat.Date;

    /// <summary>
    /// Determines whether the reserved container index is among the indexes.
    /// </summary>
    /// <param name="indexes">The indexes, as listed by the server.</param>
    /// <returns>True if it is; otherwise false.</returns>
    internal static bool HasContainerIndex(IEnumerable<BsonDocument> indexes) => indexes.Any(index => index["name"].AsString == IndexName);

    /// <summary>
    /// Refuses a container that has the validator without the reserved index, or the reverse.
    /// </summary>
    /// <param name="containerName">The name of the container.</param>
    /// <param name="format">The format the validator says the container holds.</param>
    /// <param name="indexes">The indexes of the container, as listed by the server.</param>
    /// <exception cref="IncompleteTextTimeContainer">Only one of the two is present.</exception>
    /// <remarks>Nothing is repaired: the name may refer to another container by the time a repair would run.</remarks>
    internal static void ThrowIfIncomplete(string containerName, TimeOfDayFormat format, IEnumerable<BsonDocument> indexes)
    {
        var hasValidator = format == TimeOfDayFormat.Text;
        if (hasValidator != HasContainerIndex(indexes))
        {
            throw new IncompleteTextTimeContainer(containerName);
        }
    }
}
