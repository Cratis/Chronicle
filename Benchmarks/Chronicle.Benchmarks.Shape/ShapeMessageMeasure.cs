// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A measurement of a session's registration messages.
/// </summary>
/// <param name="Messages">The number of requests.</param>
/// <param name="Bytes">The number of protobuf wire bytes.</param>
/// <param name="Digest">The lowercase SHA-256 digest of the framed messages.</param>
public sealed record ShapeMessageMeasure(int Messages, long Bytes, string Digest);
