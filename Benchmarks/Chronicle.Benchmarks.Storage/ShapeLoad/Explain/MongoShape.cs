// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A captured MongoDB read.</summary>
/// <param name="Command">The replayable command without the session envelope.</param>
internal sealed record MongoShape(BsonDocument Command) : CapturedShape;
