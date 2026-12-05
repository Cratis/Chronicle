// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Observation.for_PartitionRebuildFutures;

public class when_asking_with_the_current_stamp : given.partition_rebuild_futures
{
    ProjectionFuture _first;
    ProjectionFuture _added;
    ProjectionFuturesSnapshot _cold;
    ProjectionFuturesSnapshot _current;
    ProjectionFuturesSnapshot _afterDuplicate;
    ProjectionFuturesSnapshot _afterAdd;
    ProjectionFuturesSnapshot _afterResolve;

    async Task Because()
    {
        _first = Future(1);
        await _futures.AddFuture(_first);
        _cold = await _futures.GetFuturesIfChanged(null);
        _current = await _futures.GetFuturesIfChanged(_cold.Stamp);
        await _futures.AddFuture(Future(1));
        _afterDuplicate = await _futures.GetFuturesIfChanged(_cold.Stamp);
        _added = Future(2);
        await _futures.AddFuture(_added);
        _afterAdd = await _futures.GetFuturesIfChanged(_cold.Stamp);
        await _futures.ResolveFuture(_first.Id);
        _afterResolve = await _futures.GetFuturesIfChanged(_afterAdd.Stamp);
    }

    [Fact] void should_return_the_futures_to_a_caller_without_a_stamp() => _cold.Futures.ShouldContainOnly(_first);
    [Fact] void should_not_return_the_futures_for_the_current_stamp() => _current.Futures.ShouldBeNull();
    [Fact] void should_report_the_pending_count_for_the_current_stamp() => _current.Count.ShouldEqual(1);
    [Fact] void should_not_move_the_stamp_for_a_duplicate_add() => _afterDuplicate.Futures.ShouldBeNull();
    [Fact] void should_return_the_futures_after_an_add() => _afterAdd.Futures!.Count().ShouldEqual(2);
    [Fact] void should_return_the_futures_after_a_resolve() => _afterResolve.Futures.ShouldContainOnly(_added);
}
