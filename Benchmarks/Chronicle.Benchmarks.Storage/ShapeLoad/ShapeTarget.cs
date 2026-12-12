// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>An indexed storage sequence to receive a synthetic namespace.</summary>
/// <param name="Namespace">The catalog namespace name.</param>
/// <param name="Location">The database/collection or table name.</param>
/// <param name="Storage">The provider storage.</param>
internal sealed record ShapeTarget(string Namespace, string Location, IEventSequenceStorage Storage);
