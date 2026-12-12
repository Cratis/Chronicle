// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// A note was put on stock. It is used by no other specification.
/// </summary>
/// <param name="Note">The note.</param>
[EventType]
public record StockNoted(string Note);
