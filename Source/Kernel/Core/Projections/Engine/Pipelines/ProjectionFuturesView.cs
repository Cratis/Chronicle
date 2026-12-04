// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Represents one consistent observation of a projection's pending futures.
/// </summary>
/// <param name="Stamp">The <see cref="ProjectionFuturesStamp"/> the list belongs to.</param>
/// <param name="Futures">The pending futures.</param>
/// <param name="Converted">The converted events of the futures, keyed by future identifier.</param>
public sealed record ProjectionFuturesView(
    ProjectionFuturesStamp? Stamp,
    IReadOnlyList<ProjectionFuture> Futures,
    ConcurrentDictionary<ProjectionFutureId, AppendedEvent> Converted);
