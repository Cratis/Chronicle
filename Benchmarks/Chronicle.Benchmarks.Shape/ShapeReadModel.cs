// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A synthetic read model definition.
/// </summary>
/// <param name="Identifier">The synthetic read model ID.</param>
/// <param name="Properties">The number of modeled properties.</param>
public sealed record ShapeReadModel(string Identifier, int Properties);
