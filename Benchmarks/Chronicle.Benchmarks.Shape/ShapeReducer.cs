// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The read model and inputs for a synthetic reducer.
/// </summary>
/// <param name="Identifier">The synthetic reducer ID.</param>
/// <param name="ReadModel">The output read model ID.</param>
/// <param name="EventTypeIds">The event type IDs consumed.</param>
public sealed record ShapeReducer(string Identifier, string ReadModel, ImmutableArray<string> EventTypeIds);
