// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

public class a_pending_future_with_content : a_parking_futures_grain
{
    protected ProjectionFuture _future;
    protected ProjectionFutures _grain;
    protected bool _isParked;

    protected async Task ParkFuture(ProjectionFuture? future = null)
    {
        _future = future ?? _future;
        await _persisted.Save(_projectionId, _future);
        _grain = await Activate();
        _isParked = await _grain.ReportNotApplicable(_future.Id, ParkReason.ChildPathNotFound, _currentSequence);
    }

    void Establish() => _future = Future(1, 90_000);
}
