// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Fluent projection for <see cref="DepotWorkerBoard"/> where one event adds a plain value before it adds a keyed child.
/// </summary>
public class DepotWorkerBoardProjection : IProjectionFor<DepotWorkerBoard>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<DepotWorkerBoard> builder) => builder
        .From<ShiftLogged>(from => from.AddChild(_ => _.Workers, e => e.Worker))
        .Children(_ => _.Shifts, shifts => shifts
            .IdentifiedBy(_ => _.Worker)
            .From<ShiftLogged>(from => from.UsingKey(e => e.Worker)));
}
