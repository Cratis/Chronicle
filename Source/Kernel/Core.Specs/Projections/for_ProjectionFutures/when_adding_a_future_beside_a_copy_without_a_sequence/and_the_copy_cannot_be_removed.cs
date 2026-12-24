// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_adding_a_future_beside_a_copy_without_a_sequence;

public class and_the_copy_cannot_be_removed : given.a_copy_without_a_sequence
{
    ProjectionFuture _added;
    IEnumerable<ProjectionFutureId> _afterFailure;
    IEnumerable<ProjectionFutureId> _afterDeferringAgain;

    async Task Because()
    {
        _added = CreateFuture("another-source", _eventType);
        _removalFails = true;
        await Add(_added, pinned: false, asReference: true);
        _afterFailure = await HeldFutures();

        _removalFails = false;
        await Add(CreateFuture("another-source", _eventType), pinned: false, asReference: true);
        _afterDeferringAgain = await HeldFutures();
    }

    [Fact] void should_hold_both_futures() => _afterFailure.ShouldContainOnly(_copy.Id, _added.Id);
    [Fact] void should_remove_the_copy_when_the_event_is_deferred_again() => _afterDeferringAgain.ShouldContainOnly(_added.Id);
}
