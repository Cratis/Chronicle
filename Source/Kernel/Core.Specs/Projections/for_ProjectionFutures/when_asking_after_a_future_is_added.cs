// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_asking_after_a_future_is_added : given.the_futures_grain
{
    ProjectionFuture _added;
    ProjectionFuturesStamp _before;
    ProjectionFuturesSnapshot _snapshot;

    async Task Because()
    {
        _before = (await _grain.GetFuturesIfChanged(null)).Stamp;
        _added = CreateFuture(1);
        await _grain.AddFuture(_added);
        _snapshot = await _grain.GetFuturesIfChanged(_before);
    }

    [Fact] void should_move_the_stamp() => _snapshot.Stamp.ShouldNotEqual(_before);
    [Fact] void should_return_the_futures() => _snapshot.Futures.ShouldContainOnly(_added);
    [Fact] void should_report_the_pending_count() => _snapshot.Count.ShouldEqual(1);
}
