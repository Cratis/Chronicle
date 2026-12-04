// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_asking_with_the_current_stamp : given.the_futures_grain
{
    ProjectionFuturesSnapshot _snapshot;

    async Task Because()
    {
        await _grain.AddFuture(CreateFuture(1));
        await _grain.AddFuture(CreateFuture(2));
        var current = await _grain.GetFuturesIfChanged(null);
        _snapshot = await _grain.GetFuturesIfChanged(current.Stamp);
    }

    [Fact] void should_not_return_the_futures() => _snapshot.Futures.ShouldBeNull();
    [Fact] void should_report_the_pending_count() => _snapshot.Count.ShouldEqual(2);
}
