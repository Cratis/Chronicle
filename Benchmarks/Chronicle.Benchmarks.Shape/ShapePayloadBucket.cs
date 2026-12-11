// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Defines a weighted range of ASCII JSON payload sizes.
/// </summary>
/// <param name="MinBytes">The inclusive minimum length in bytes.</param>
/// <param name="MaxBytes">The exclusive maximum length in bytes for a nonempty range.</param>
/// <param name="WeightPerMille">The share of draws assigned to this bucket.</param>
public sealed record ShapePayloadBucket(int MinBytes, int MaxBytes, int WeightPerMille);
