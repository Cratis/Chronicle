// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;

/// <summary>
/// The event used by the branch round trip.
/// </summary>
/// <param name="Price">The new price.</param>
[EventType]
public record PriceChanged(decimal Price);
