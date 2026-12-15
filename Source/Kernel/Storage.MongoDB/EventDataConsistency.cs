// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Resolves consistency settings for event data without changing the MongoDB client settings.
/// </summary>
internal static class EventDataConsistency
{
    /// <summary>
    /// Resolves options for scoped collection handles. Linearizable and Snapshot are permitted
    /// on collection handles and are preserved; unset and weaker read concerns use Majority.
    /// </summary>
    /// <param name="configured">The settings of the MongoDB client serving the data.</param>
    /// <returns>The effective collection settings.</returns>
    internal static MongoCollectionSettings ResolveCollection(MongoClientSettings configured) => new()
    {
        ReadPreference = ReadPreference.Primary,
        ReadConcern = configured.ReadConcern.Level is ReadConcernLevel.Linearizable or ReadConcernLevel.Snapshot
            ? configured.ReadConcern
            : ReadConcern.Majority,
        WriteConcern = ResolveWriteConcern(configured.WriteConcern)
    };

    /// <summary>
    /// Resolves options for batch and effect-receipt transactions. These transactions use Majority;
    /// Linearizable is not valid in transactions.
    /// </summary>
    /// <param name="configured">The settings of the MongoDB client serving the data.</param>
    /// <returns>The effective transaction options.</returns>
    internal static TransactionOptions ResolveTransaction(MongoClientSettings configured) =>
        new(ReadConcern.Majority, ReadPreference.Primary, ResolveWriteConcern(configured.WriteConcern));

    static WriteConcern ResolveWriteConcern(WriteConcern configured) =>
        configured.W is null or WriteConcern.WCount { Value: < 2 }
            ? configured.With(w: WriteConcern.WMode.Majority)
            : configured;
}
