// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_asking_after_a_future_is_resolved : given.the_futures_grain
{
    ProjectionFuture _kept;
    ProjectionFuturesStamp _before;
    ProjectionFuturesSnapshot _snapshot;

    async Task Because()
    {
        _kept = CreateFuture(1);
        var resolved = CreateFuture(2);
        await _grain.AddFuture(_kept);
        await _grain.AddFuture(resolved);
        _before = (await _grain.GetFuturesIfChanged(null)).Stamp;
        await _grain.ResolveFuture(resolved.Id);
        _snapshot = await _grain.GetFuturesIfChanged(_before);
    }

    [Fact] void should_move_the_stamp() => _snapshot.Stamp.ShouldNotEqual(_before);
    [Fact] void should_return_the_remaining_futures() => _snapshot.Futures.ShouldContainOnly(_kept);
    [Fact] void should_report_the_pending_count() => _snapshot.Count.ShouldEqual(1);
}
