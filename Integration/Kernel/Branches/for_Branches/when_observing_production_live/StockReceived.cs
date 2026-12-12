// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// A delivery of stock was received. It is used by no other specification.
/// </summary>
/// <param name="Amount">The amount received.</param>
[EventType]
public record StockReceived(int Amount);
