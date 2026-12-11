// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The read model and inputs for a synthetic projection.
/// </summary>
/// <param name="Identifier">The synthetic projection ID.</param>
/// <param name="ReadModel">The output read model ID.</param>
/// <param name="EventTypeIds">The root event type IDs.</param>
/// <param name="ChildEventTypeIds">The child event type IDs.</param>
/// <param name="JoinEventTypeIds">The joined event type IDs.</param>
public sealed record ShapeProjection(
    string Identifier,
    string ReadModel,
    ImmutableArray<string> EventTypeIds,
    ImmutableArray<string> ChildEventTypeIds,
    ImmutableArray<string> JoinEventTypeIds);
