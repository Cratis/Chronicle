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
}
