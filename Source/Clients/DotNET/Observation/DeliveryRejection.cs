// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Why an observation delivery could not start.
/// </summary>
internal enum DeliveryRejection
{
    /// <summary>The observer has no room for another pending delivery.</summary>
    QueueFull = 0,

    /// <summary>The deadline passed before the delivery could start.</summary>
    Stale = 1
}
