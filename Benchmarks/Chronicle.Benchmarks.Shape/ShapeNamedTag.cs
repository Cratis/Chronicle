// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A named tag on a generated event.
/// </summary>
/// <param name="Name">The synthetic tag name.</param>
/// <param name="Value">The synthetic tag value.</param>
public sealed record ShapeNamedTag(string Name, string Value);
