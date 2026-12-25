// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Defines what a subscriber did with a <see cref="PartitionRebuildDelivery"/>.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.PartitionRebuildAnswer")]
public enum PartitionRebuildAnswer
{
    /// <summary>
    /// The subscriber did not treat the delivery as a rebuild. This is what an older subscriber answers.
    /// </summary>
    NotConfirmed = 0,

    /// <summary>
    /// The events are folded into the rebuild. The stored read model is unchanged.
    /// </summary>
    Folded = 1,

    /// <summary>
    /// The subscriber does not hold the rebuild the delivery continues, so it must start over.
    /// </summary>
    SessionLost = 2,

    /// <summary>
    /// The rebuilt read model is stored.
    /// </summary>
    Committed = 3,

    /// <summary>
    /// The stored read model covers later events than the rebuild, so nothing was stored.
    /// </summary>
    Superseded = 4
}
