// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Provides native client access to MongoDB provider internals only.
/// </summary>
internal static class MongoDatabaseClientExtensions
{
    /// <summary>
    /// Gets the shared client, checking the handle if it is releasable.
    /// </summary>
    /// <param name="database">The database used by the provider.</param>
    /// <returns>The native client.</returns>
    internal static IMongoClient GetNativeClient(this IMongoDatabase database) =>
        database is ReleasableMongoDatabase releasable ? releasable.NativeClient : database.Client;

    /// <summary>
    /// Keeps the database admitted for the lifetime of the returned scope, so a removal of the database waits for it. Use it to span a transaction.
    /// </summary>
    /// <param name="database">The database the transaction writes to.</param>
    /// <returns>The admission scope; a no-op scope for databases that are not releasable.</returns>
    internal static MongoAdmission Admit(this IMongoDatabase database) =>
        database is ReleasableMongoDatabase releasable ? releasable.Release.Admit() : default;

    /// <summary>
    /// Keeps the database the client belongs to admitted for the lifetime of the returned scope.
    /// </summary>
    /// <param name="client">The client of the database the transaction writes to.</param>
    /// <returns>The admission scope; a no-op scope for clients that are not releasable.</returns>
    internal static MongoAdmission Admit(this IMongoClient client) =>
        client is ReleasableMongoClient releasable ? releasable.Admit() : default;
}
