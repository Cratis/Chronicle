// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The exception that is thrown when a collection name for a rehearsal or branch cannot be used in MongoDB.
/// </summary>
/// <param name="collectionName">The collection name that was refused.</param>
/// <param name="reason">Why it was refused.</param>
public class InvalidCollectionName(string collectionName, string reason) : Exception($"'{collectionName}' cannot be used as a MongoDB collection name: {reason}.");
