// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Specifies observer fan-in and how often projections have children or joins.
/// </summary>
/// <param name="ReactorEventTypes">The number of event types per reactor.</param>
/// <param name="ReducerEventTypes">The number of event types per reducer.</param>
/// <param name="ProjectionEventTypes">The number of root event types per projection.</param>
/// <param name="ProjectionChildEvery">One in this many projections has child events.</param>
/// <param name="ProjectionJoinEvery">One in this many projections has a join event.</param>
public sealed record ShapeObserverSettings(
    int ReactorEventTypes,
    int ReducerEventTypes,
    int ProjectionEventTypes,
    int ProjectionChildEvery,
    int ProjectionJoinEvery);
