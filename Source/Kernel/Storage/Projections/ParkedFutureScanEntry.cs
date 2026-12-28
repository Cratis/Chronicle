// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Projections;

/// <summary>
/// Identifies a parked future during an erasure sweep without reading its event.
/// </summary>
/// <param name="Id">The identifier of the parked future.</param>
/// <param name="SequenceNumber">The sequence number of the future's event.</param>
/// <param name="HoldsContent">Whether the future is neither a reference nor stripped.</param>
public record ParkedFutureScanEntry(ProjectionFutureId Id, EventSequenceNumber SequenceNumber, bool HoldsContent);
