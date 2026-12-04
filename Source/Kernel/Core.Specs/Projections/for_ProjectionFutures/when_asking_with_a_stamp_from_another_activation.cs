// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_asking_with_a_stamp_from_another_activation : given.the_futures_grain
{
    ProjectionFuture _future;
    ProjectionFuturesSnapshot _snapshot;

    async Task Because()
    {
        _future = CreateFuture(1);
        await _grain.AddFuture(_future);
        var current = await _grain.GetFuturesIfChanged(null);
        _snapshot = await _grain.GetFuturesIfChanged(new ProjectionFuturesStamp(Guid.NewGuid(), current.Stamp.Version));
    }

    [Fact] void should_return_the_futures() => _snapshot.Futures.ShouldContainOnly(_future);
}
