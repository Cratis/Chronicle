// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A captured SQL read.</summary>
/// <param name="Query">The statement and bound parameter values.</param>
internal sealed record SqlShape(CapturedQuery Query) : CapturedShape;
