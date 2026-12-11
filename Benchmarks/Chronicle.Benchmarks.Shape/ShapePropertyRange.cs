// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// An inclusive range of property counts.
/// </summary>
/// <param name="Min">The minimum property count.</param>
/// <param name="Max">The maximum property count.</param>
public sealed record ShapePropertyRange(int Min, int Max);
