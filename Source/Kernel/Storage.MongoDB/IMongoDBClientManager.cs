// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Defines a manager of <see cref="IMongoClient"/> instances.
/// </summary>
public interface IMongoDBClientManager
{
    /// <summary>
    /// Get a <see cref="IMongoClient"/> for a specific <see cref="MongoClientSettings"/>.
    /// </summary>
    /// <param name="settings"><see cref="MongoClientSettings"/> to get for.</param>
    /// <returns><see cref="IMongoClient"/> instance.</returns>
    IMongoClient GetClientFor(MongoClientSettings settings);

    /// <summary>Acquires a client reference for an open database handle.</summary>
    /// <param name="settings">The client settings.</param>
    /// <returns>The client, to be released when the handle is no longer used.</returns>
    IMongoClient Acquire(MongoClientSettings settings) => GetClientFor(settings);

    /// <summary>Releases a reference to an acquired client. Managers that only supply permanent clients do not retire them.</summary>
    /// <param name="client">The acquired client.</param>
    void Release(IMongoClient client)
    {
    }
}
