// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents the pending futures of a projection, returned only when they changed since the caller last saw them.
/// </summary>
/// <param name="Stamp">The <see cref="ProjectionFuturesStamp"/> of the current state.</param>
/// <param name="Futures">The pending futures, or <see langword="null"/> when the caller's stamp is current.</param>
/// <param name="Count">The number of pending futures.</param>
[GenerateSerializer]
[Alias(nameof(ProjectionFuturesSnapshot))]
public record ProjectionFuturesSnapshot(
    [property: Id(0)] ProjectionFuturesStamp Stamp,
    [property: Id(1)] IEnumerable<ProjectionFuture>? Futures,
    [property: Id(2)] int Count);
