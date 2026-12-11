// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A registration barrier. Order within a wave is unspecified and requests may run concurrently.
/// </summary>
/// <param name="Kind">The stage of registration.</param>
/// <param name="Requests">The contract requests for the stage.</param>
public sealed record ShapeWave(ShapeWaveKind Kind, ImmutableArray<object> Requests);
