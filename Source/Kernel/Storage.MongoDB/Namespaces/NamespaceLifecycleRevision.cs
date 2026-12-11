// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson.Serialization.Attributes;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces;

/// <summary>Tracks lifecycle changes without decoding the full lifecycle for the observation.</summary>
/// <param name="Id">The persisted lifecycle identifier.</param>
/// <param name="Revision">The persisted lifecycle revision, used to detect changes after reconnecting.</param>
[BsonIgnoreExtraElements]
internal record NamespaceLifecycleRevision(
    [property: BsonId] string Id,
    [property: BsonElement("revision")] long Revision);
