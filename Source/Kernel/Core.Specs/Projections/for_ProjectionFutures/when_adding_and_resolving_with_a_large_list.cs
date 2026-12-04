// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_and_resolving_with_a_large_list : given.the_futures_grain
{
    const int Count = 10_000;
    ProjectionFuture[] _futures;
    int _pendingAfterDuplicate;
    IEnumerable<ProjectionFuture> _afterHalfResolved;
    IEnumerable<ProjectionFuture> _afterAllResolved;

    async Task Because()
    {
        _futures = [.. Enumerable.Range(1, Count).Select(index => CreateFuture((ulong)index))];
        foreach (var future in _futures) await _grain.AddFuture(future);
        _pendingAfterDuplicate = await _grain.AddFuture(CreateFuture(Count));
        foreach (var future in _futures.Take(Count / 2)) await _grain.ResolveFuture(future.Id);
        _afterHalfResolved = [.. await _grain.GetFutures()];
        foreach (var future in _futures.Skip(Count / 2)) await _grain.ResolveFuture(future.Id);
        _afterAllResolved = [.. await _grain.GetFutures()];
    }

    [Fact] void should_reject_the_duplicate() => _pendingAfterDuplicate.ShouldEqual(Count);
    [Fact] void should_keep_the_unresolved_half() => _afterHalfResolved.Select(future => future.Id).ShouldEqual(_futures.Skip(Count / 2).Select(future => future.Id));
    [Fact] void should_resolve_every_future() => _afterAllResolved.ShouldBeEmpty();
}
