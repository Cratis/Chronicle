// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The exception that is thrown when a <see cref="MongoDBClientManager"/> is given a client factory that cannot create owned clients.
/// </summary>
/// <param name="factoryType">The type of the factory that was refused.</param>
public class MongoDBClientFactoryDoesNotCreateOwnedClients(Type factoryType)
    : Exception($"The MongoDB client factory '{factoryType.FullName}' does not implement {nameof(IMongoDBOwnedClientFactory)}. Chronicle opens every MongoDB client, permanent or leased, through {nameof(IMongoDBOwnedClientFactory)}.{nameof(IMongoDBOwnedClientFactory.CreateOwned)}: implement it on the factory, or register an {nameof(IMongoDBOwnedClientFactory)} alongside it.");
