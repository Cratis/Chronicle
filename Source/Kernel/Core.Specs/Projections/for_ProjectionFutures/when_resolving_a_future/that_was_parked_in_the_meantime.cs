// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_resolving_a_future;

public class that_was_parked_in_the_meantime : given.a_parking_futures_grain
{
    ProjectionFuture _future;
    ProjectionFutures _grain;
    int _countBefore;

    async Task Establish()
    {
        _future = Reference(1);
        _grain = await Activate();
        await _grain.AddFutureReference(_future, pinned: false);
        await _grain.ReportNotApplicable(_future.Id, ParkReason.ChildPathNotFound, _currentSequence);
        _countBefore = await _grain.GetParkedCount();
    }

    async Task Because() => await _grain.ResolveFuture(_future.Id);

    [Fact] void should_have_been_parked() => _countBefore.ShouldEqual(1);
    [Fact] async Task should_remove_it_from_storage() => (await Parked()).Length.ShouldEqual(0);
    [Fact] async Task should_not_count_it() => (await _grain.GetParkedCount()).ShouldEqual(0);
    [Fact] async Task should_store_the_event_when_it_is_delivered_again() => (await _grain.AddFutureReference(Reference(1), pinned: false)).ShouldEqual(1);
}
