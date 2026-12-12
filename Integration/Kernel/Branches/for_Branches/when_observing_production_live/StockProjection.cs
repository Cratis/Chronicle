// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// Counts the deliveries of stock and keeps its note.
/// </summary>
public class StockProjection : IProjectionFor<Stock>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<Stock> builder) => builder
        .From<StockReceived>(from => from.Increment(model => model.Received))
        .From<StockNoted>(from => from.Set(model => model.Note).To(@event => @event.Note));
}
