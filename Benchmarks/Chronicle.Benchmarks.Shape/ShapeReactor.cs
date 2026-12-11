// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The inputs for a synthetic reactor.
/// </summary>
/// <param name="Identifier">The synthetic reactor ID.</param>
/// <param name="EventTypeIds">The event type IDs consumed.</param>
public sealed record ShapeReactor(string Identifier, ImmutableArray<string> EventTypeIds);
