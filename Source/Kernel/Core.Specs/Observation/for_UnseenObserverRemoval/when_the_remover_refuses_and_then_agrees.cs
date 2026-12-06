// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval;

public class when_the_remover_refuses_and_then_agrees : given.an_unseen_observer_removal
{
    int _refused;
    int _later;

    async Task Because()
    {
        _removalResult = ObserverRemovalResult.Subscribed(First);
        _refused = await _removal.Sweep();
        _removalResult = ObserverRemovalResult.Removed;
        _later = await _removal.Sweep();
    }

    [Fact] void should_not_remove_it_when_refused() => _refused.ShouldEqual(0);
    [Fact] void should_remove_it_on_a_later_pass() => _later.ShouldEqual(1);
    [Fact] void should_have_removed_it() => _removed.ShouldContainOnly("stale");

    protected override Task Seed() => Observer("stale", Old, Old);
}
