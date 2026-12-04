// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Identifies one observed state of a projection futures store, so a caller can tell whether its copy is current.
/// </summary>
/// <param name="Activation">The identifier of the activation that issued the stamp.</param>
/// <param name="Version">The number of changes the activation has made to the futures.</param>
[GenerateSerializer]
[Alias(nameof(ProjectionFuturesStamp))]
public record ProjectionFuturesStamp(
    [property: Id(0)] Guid Activation,
    [property: Id(1)] long Version);
